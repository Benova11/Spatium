using System;
using System.Threading;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Headless;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Proving
{
    /// <summary>
    /// The reference <see cref="IAscentRunner"/>: a fresh world (<see cref="IFlightWorld"/>) per flight (<see cref="IHeadlessWorldFactory"/>), the
    /// vehicle built on the site's pad and the ascent program engaged once on its input — exactly as the game engages it — then one fixed step per
    /// frame (<see cref="ISimulationCoordinator.Advance"/> of one fixed step: the coordinator's step-per-frame limit never bites) until the program
    /// completes, lets go, the vehicle is lost or the time limit passes. The engine-out plan shuts one first-stage engine down between steps.
    /// The outcome's kind and reason come from the program's own verdict (<see cref="ProgramOutcome"/>), the structure's first failure and the
    /// final orbit. Deterministic: the same flight gives the same outcome on any thread.
    /// </summary>
    public sealed class AscentRunner : IAscentRunner
    {
        /// <summary>Cancellation is checked this often, steps.</summary>
        const int CancellationStride = 256;

        /// <summary>A vehicle still on the pad this long after the program engaged never leaves it, s (LV-1's clamps release within 5 s).</summary>
        public const double PadTimeout = 60.0;

        readonly IHeadlessWorldFactory _worlds;

        public AscentRunner(IHeadlessWorldFactory worlds)
        {
            _worlds = worlds;
        }

        public AscentOutcome Fly(AscentFlight flight, CancellationToken cancellation)
        {
            var relay = new ProbeRelay();
            var events = new FlightEventLog();
            IFlightWorld world = _worlds.Create(flight.Vehicle.Parts, relay, events);
            VehicleBlueprint blueprint = flight.Vehicle.Blueprint;
            VehicleId id = world.Factory.Create(blueprint, world.Pads.OnPad(blueprint, flight.Site, world.Universe.Time)).Id;
            var recorder = new AscentRecorder(new AscentBudget(world.Mass, world.Frames, world.Parts), world.Conditions, id);
            relay.Forward(recorder);
            var shutdown = new EngineShutdown(world.Parts, world.EventSink);
            int engineOutPart = flight.EngineOut.AfterLiftOff < double.PositiveInfinity ? FirstStageEngine(blueprint, flight.Vehicle.Parts) : -1;
            bool engineLost = false;
            int engineOut = -1;
            double propulsionLost = double.NaN;
            double engaged = world.Universe.Time;

            world.Universe.TryGetVehicle(id, out VehicleState onPad);
            LaunchFacts facts = LaunchFacts.Read(world, onPad, flight.Site);

            AscentParameters program = flight.Program;
            world.Inputs.Write(id, new ControlInput(0, 0, 0, 0, AttitudeMode.StabilityAssist, Vector3d.UnitZ, 0).WithAscent(program));
            double step = world.FixedStep;
            long limit = (long)System.Math.Ceiling(flight.TimeLimit / step);
            long padLimit = (long)System.Math.Ceiling(PadTimeout / step);
            long steps = 0;
            AscentOutcomeKind? end = null;
            for (; steps < limit; steps++)
            {
                if (steps % CancellationStride == 0)
                {
                    cancellation.ThrowIfCancellationRequested();
                }

                double launch = recorder.Budget.LaunchTime;
                if (engineOutPart >= 0 && !engineLost && !double.IsNaN(launch) && world.Universe.Time - launch >= flight.EngineOut.AfterLiftOff
                    && world.Universe.TryGetVehicle(id, out VehicleState burning))
                {
                    engineLost = true;
                    engineOut = shutdown.ShutDown(burning, engineOutPart, world.Universe.Time) ? engineOutPart : -1;
                }

                if (double.IsNaN(propulsionLost) && !double.IsNaN(launch) && world.Universe.Time - launch >= flight.PropulsionLoss.AfterLiftOff
                    && world.Universe.TryGetVehicle(id, out VehicleState failing))
                {
                    propulsionLost = world.Universe.Time - launch;
                    PropulsionLoss.Apply(shutdown, failing, world.Universe.Time);
                }

                world.Coordinator.Advance(step);
                if (world.Coordinator.StepsLastFrame != 1)
                {
                    throw new InvalidOperationException("A headless frame took other than one fixed step.");
                }

                if (!world.Universe.TryGetVehicle(id, out VehicleState vehicle))
                {
                    steps++;
                    end = AscentOutcomeKind.BrokeUp;
                    break;
                }

                FlightProgramState state = vehicle.Program;
                AscentVerdict verdict = AscentEnd.Of(world.Reader(vehicle), world.Guidance, program);
                if (verdict == AscentVerdict.ReachedOrbit)
                {
                    end = AscentOutcomeKind.ReachedOrbit;
                    steps++;
                    break;
                }

                if (verdict == AscentVerdict.Ended)
                {
                    steps++;
                    end = Kind(state.Outcome, vehicle, events, program);
                    break;
                }

                if (vehicle.Situation == Situation.Prelaunch && steps >= padLimit)
                {
                    steps++;
                    end = AscentOutcomeKind.NeverLeftPad;
                    break;
                }
            }

            return Outcome(world, id, end ?? AscentOutcomeKind.TimedOut, recorder, events, program, facts, steps, engineOut, engaged, propulsionLost);
        }

        /// <summary>The kind of an end other than completion: the program's verdict first, then a failure seen by the structure, then the state.</summary>
        static AscentOutcomeKind Kind(ProgramOutcome outcome, VehicleState vehicle, FlightEventLog events, AscentParameters program)
        {
            if (events.Broke || outcome == ProgramOutcome.BrokenUp)
            {
                return AscentOutcomeKind.BrokeUp;
            }

            switch (outcome)
            {
                case ProgramOutcome.Refused:
                    return AscentOutcomeKind.NeverLeftPad;
                case ProgramOutcome.GuidanceDidNotConverge:
                    return AscentOutcomeKind.GuidanceDidNotConverge;
                case ProgramOutcome.OrbitMissed:
                    return AscentOutcomeKind.MissedOrbit;
                default:
                    return vehicle.Situation == Situation.Prelaunch ? AscentOutcomeKind.NeverLeftPad : AscentOutcomeKind.FellShort;
            }
        }

        AscentOutcome Outcome(IFlightWorld world, VehicleId id, AscentOutcomeKind kind, AscentRecorder recorder, FlightEventLog events,
            AscentParameters program, LaunchFacts facts, long steps, int engineOutPart, double engaged, double propulsionLost)
        {
            world.Universe.TryGetVehicle(id, out VehicleState vehicle);
            double apoapsis = double.NaN, periapsis = double.NaN, inclination = double.NaN;
            if (vehicle != null && vehicle.Situation != Situation.Destroyed && world.Orbits.TryGet(id, out OrbitReadout orbit))
            {
                apoapsis = orbit.Orbit.ApoapsisAltitude;
                periapsis = orbit.Orbit.PeriapsisAltitude;
                inclination = orbit.Orbit.Inclination;
            }

            double residual = vehicle == null || vehicle.Situation == Situation.Destroyed ? 0 : Residual(world, vehicle);
            double shortfall = 0;
            if (kind == AscentOutcomeKind.FellShort && vehicle != null)
            {
                shortfall = Shortfall(world, vehicle, residual, program);
            }

            double launch = recorder.Budget.LaunchTime;
            double flightTime = double.IsNaN(launch) ? 0 : world.Universe.Time - launch;
            AscentBreak? breakup = null;
            if (events.Broke)
            {
                PartBroken first = events.FirstBreak;
                recorder.Joint(first.PartInstanceId, out string parent, out string child);
                breakup = new AscentBreak(double.IsNaN(launch) ? 0 : first.Time - launch, parent, child, first.Component, recorder.DynamicPressure);
            }

            DynamicPressurePeak maxQ = vehicle?.MaxDynamicPressure ?? default;
            string reason = Reason(kind, apoapsis, periapsis, inclination, residual, shortfall, breakup, vehicle, facts, flightTime);
            return new AscentOutcome(kind, reason, apoapsis, periapsis, inclination, residual, shortfall, maxQ.DynamicPressure, maxQ.Altitude,
                recorder.MaxUtilisation, recorder.WorstJoint, breakup, recorder.Budget.Losses, steps, flightTime, facts, engineOutPart,
                vehicle != null && vehicle.Situation != Situation.Destroyed ? new AscentEndState(vehicle.ReferenceBody, vehicle.State, world.Universe.Time) : default,
                Timeline(events, launch, engaged, maxQ, propulsionLost, flightTime));
        }

        static AscentTimeline Timeline(FlightEventLog events, double launch, double engaged, DynamicPressurePeak maxQ, double propulsionLost, double flightTime)
        {
            if (double.IsNaN(launch))
            {
                return AscentTimeline.Empty;
            }

            var separations = new AscentSeparation[events.Separations.Count];
            for (int i = 0; i < separations.Length; i++)
            {
                separations[i] = new AscentSeparation(events.Separations[i].Time - launch, events.Separations[i].PartInstanceId);
            }

            return new AscentTimeline(launch - engaged, maxQ.DynamicPressure > 0 ? maxQ.Time - launch : double.NaN, separations, propulsionLost, flightTime);
        }

        static string Reason(AscentOutcomeKind kind, double apoapsis, double periapsis, double inclination, double residual, double shortfall,
            AscentBreak? breakup, VehicleState vehicle, LaunchFacts facts, double flightTime)
        {
            switch (kind)
            {
                case AscentOutcomeKind.ReachedOrbit:
                    return $"reached {apoapsis / 1000:F0} × {periapsis / 1000:F0} km at {inclination * MathD.RadiansToDegrees:F2}° in {flightTime:F0} s, {residual:F0} m/s left";
                case AscentOutcomeKind.NeverLeftPad:
                    return vehicle != null && vehicle.Program.Outcome == ProgramOutcome.Refused
                        ? $"never left the pad: the program refused ({vehicle.Program.Refusal})"
                        : $"never left the pad: lift-off thrust-to-weight {facts.LiftOffThrustToWeight:F2}";
                case AscentOutcomeKind.BrokeUp:
                    return breakup.HasValue ? "broke up: " + breakup.Value : "broke up (the vehicle was lost)";
                case AscentOutcomeKind.FellShort:
                    return vehicle != null && vehicle.Situation == Situation.Destroyed
                        ? $"fell back and was lost at T+{flightTime:F0} s"
                        : $"fell short by {shortfall:F0} m/s at T+{flightTime:F0} s ({vehicle?.Program.Outcome})";
                case AscentOutcomeKind.GuidanceDidNotConverge:
                    return $"guidance did not converge (T+{flightTime:F0} s)";
                case AscentOutcomeKind.MissedOrbit:
                    return $"missed the orbit: {apoapsis / 1000:F0} × {periapsis / 1000:F0} km at cut-off";
                default:
                    return $"nothing decided in {flightTime:F0} s";
            }
        }

        /// <summary>The Δv left on the stages the ascent may still fire (up to the payload marker), m/s.</summary>
        static double Residual(IFlightWorld world, VehicleState vehicle)
        {
            var stages = new StageSummary[8];
            return AscentEnd.Residual(world.Stages, vehicle.Id, vehicle.AscentStageLimit, ref stages);
        }

        /// <summary>
        /// The Δv missing: the program's own figure when it gave up for want of Δv; else, with powered guidance running, |v_go| less what is
        /// left; else (before the hand-over) the circular speed at the target less the inertial speed now.
        /// </summary>
        static double Shortfall(IFlightWorld world, VehicleState vehicle, double residual, AscentParameters program)
        {
            if (vehicle.Program.Outcome == ProgramOutcome.InsufficientDeltaV)
            {
                return vehicle.Program.Report.Value1;
            }

            PoweredGuidanceMemory memory = vehicle.Program.Guidance;
            if (memory.Status != PoweredGuidanceStatus.Idle)
            {
                return System.Math.Max(0, memory.VelocityToGo.Magnitude - residual);
            }

            CelestialBodyDefinition body = world.Catalog.Get(vehicle.ReferenceBody);
            return System.Math.Max(0, System.Math.Sqrt(body.GravitationalParameter / (body.Radius + program.TargetAltitude)) - vehicle.Velocity.Magnitude);
        }

        /// <summary>The engine part the plan shuts down: the first engine the blueprint's first stage lists (−1 when it lists none).</summary>
        static int FirstStageEngine(VehicleBlueprint blueprint, PartCatalog parts)
        {
            if (blueprint.Stages.Count == 0)
            {
                return -1;
            }

            foreach (int instance in blueprint.Stages[0].PartInstanceIds)
            {
                foreach (PartPlacement placement in blueprint.Parts)
                {
                    if (placement.InstanceId == instance)
                    {
                        foreach (IPartModuleDefinition module in parts.Get(placement.PartId).Modules)
                        {
                            if (module is EngineModuleDefinition)
                            {
                                return instance;
                            }
                        }
                    }
                }
            }

            return -1;
        }
    }
}

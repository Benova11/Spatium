using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Recovery;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Mission
{
    /// <summary>
    /// Keeps <see cref="UniverseState.Mission"/> (<see cref="MissionRecord"/>; UX §10.4): last in the step order, it watches the active vehicle
    /// from its lift-off and records the milestones (lift-off, orbit, sphere changes, landing, surface lift-off, the entry interface, the
    /// parachutes, splashdown or loss) and each burn — from the first step with thrust to <see cref="BurnGap"/> without (a staging gap
    /// inside a burn is part of it; on the ground it has ended) — with its Δv flown (Σ |Δ sensed| per step, the programs' own
    /// measure), the program that flew it, the node's Δv when a node was flown, and its leg from
    /// <see cref="IMissionLegRules"/>. Deterministic; allocation-free once warm.
    /// </summary>
    public sealed class MissionRecorderPhase : ISimulationPhase
    {
        /// <summary>A burn has ended after this long without thrust, s (EXEC's STAGE and a staging gap are shorter).</summary>
        public const double BurnGap = 5.0;

        readonly IBodyCatalog _bodies;
        readonly IBodyFrames _frames;
        readonly IParachuteReadouts _chutes;
        readonly IMissionLegRules _rules;
        readonly IOrbitMath _orbits;
        readonly IMissionVehicleFacts _facts;
        readonly ParachuteSetReadout[] _sets = new ParachuteSetReadout[8];

        public MissionRecorderPhase(IBodyCatalog bodies, IBodyFrames frames, IParachuteReadouts chutes, IMissionLegRules rules, IOrbitMath orbits,
            IMissionVehicleFacts facts)
        {
            _facts = facts;
            _bodies = bodies;
            _frames = frames;
            _chutes = chutes;
            _rules = rules;
            _orbits = orbits;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            MissionRecord record = universe.Mission;
            double now = context.Time + context.DeltaTime;
            if (record.Progress == MissionProgress.Ended)
            {
                return;
            }

            VehicleId id = record.Vehicle.IsNone ? universe.ActiveVehicleId : record.Vehicle;
            if (!universe.TryGetVehicle(id, out VehicleState vehicle))
            {
                return;
            }

            if (record.Vehicle.IsNone)
            {
                if (vehicle.Situation == Situation.Prelaunch || vehicle.Situation == Situation.Destroyed)
                {
                    record.SeenOnPad |= vehicle.Situation == Situation.Prelaunch;
                    record.LastSituation = vehicle.Situation;
                    return;
                }

                Begin(record, vehicle, now);
            }

            // A burn that ends on the ground (the powered descent) closes before the landing moves the mission on.
            bool landing = vehicle.Situation == Situation.Landed && record.LastSituation != Situation.Landed;
            Burns(record, vehicle, now, landing);
            Situations(record, vehicle, now);
            Interface(record, vehicle, now);
            Chutes(record, vehicle, now);
            if (vehicle.Program.Active == FlightProgramId.Entry)
            {
                // ENTRY's memory clears on release: the count is kept here while it flies (the summary's and the captures' number).
                record.EntryReversals = vehicle.Program.Entry.Reversals;
            }

            record.LastSituation = vehicle.Situation;
            record.LastBody = vehicle.ReferenceBody;
            record.LastRadius = vehicle.Position.Magnitude;
        }

        /// <summary>
        /// Starts the record on <paramref name="vehicle"/>: from the pad (the lift-off), standing on an airless surface, or first seen in
        /// flight (a start placed in orbit or at the interface: no lift-off; the leg rules say where it stands).
        /// </summary>
        void Begin(MissionRecord record, VehicleState vehicle, double now)
        {
            record.Vehicle = vehicle.Id;
            record.LaunchTime = now;
            record.LastBody = vehicle.ReferenceBody;
            record.LaunchDeltaV = _facts.TotalDeltaV(vehicle.Id);
            record.CrewSeats = _facts.CrewSeats(vehicle);
            bool airless = !_bodies.Get(vehicle.ReferenceBody).Atmosphere.HasAtmosphere;
            if (vehicle.Situation == Situation.Landed && airless)
            {
                record.Progress = MissionProgress.MoonSurface;
                record.LandedAt = now;
                record.LastSituation = Situation.Landed;
            }
            else if (record.SeenOnPad || vehicle.Situation == Situation.Landed)
            {
                record.Progress = MissionProgress.Ascent;
                Add(record, MissionEventKind.LiftOff, now, vehicle, null, double.NaN, double.NaN, double.NaN);
            }
            else
            {
                record.Progress = _rules.StartInFlight(Facts(vehicle, FlightProgramId.None, now));
                record.LastSituation = vehicle.Situation;
            }
        }

        void Situations(MissionRecord record, VehicleState vehicle, double now)
        {
            if (vehicle.ReferenceBody != record.LastBody)
            {
                Add(record, MissionEventKind.SphereChange, now, vehicle, null, double.NaN, double.NaN, double.NaN);
            }

            FlightProgramState program = vehicle.Program;
            if (record.Progress == MissionProgress.Ascent && program.Outcome == ProgramOutcome.Completed && program.Report.Program == FlightProgramId.Ascent)
            {
                CelestialBodyDefinition body = _bodies.Get(vehicle.ReferenceBody);
                Apsides(vehicle, body.GravitationalParameter, out double periapsis, out double apoapsis, now);
                record.Progress = MissionProgress.ParkingOrbit;
                Add(record, MissionEventKind.OrbitReached, now, vehicle, null, periapsis - body.Radius, apoapsis - body.Radius, double.NaN);
            }

            Situation situation = vehicle.Situation;
            if (situation == record.LastSituation)
            {
                return;
            }

            bool airless = !_bodies.Get(vehicle.ReferenceBody).Atmosphere.HasAtmosphere;
            TouchdownReport touchdown = vehicle.Touchdown.LastReport;
            if (situation == Situation.Destroyed)
            {
                record.Progress = MissionProgress.Ended;
                record.EndTime = now;
                Add(record, MissionEventKind.VehicleLost, now, vehicle, null, double.NaN, double.NaN, double.NaN);
            }
            else if (situation == Situation.Landed && airless && record.LastSituation != Situation.Landed)
            {
                record.Progress = MissionProgress.MoonSurface;
                record.LandedAt = now;
                Add(record, MissionEventKind.Landing, now, vehicle, null, touchdown?.SinkRate ?? double.NaN, touchdown?.HorizontalSpeed ?? double.NaN,
                    SiteDistance(vehicle, now));
                GeodeticCoordinate site = _frames.ToGeodetic(vehicle.ReferenceBody, vehicle.Position, now);
                record.LandingSunElevation = _facts.SunElevation(vehicle.ReferenceBody, site.Latitude, site.Longitude, now);
            }
            else if (record.LastSituation == Situation.Landed && airless && (situation == Situation.Flying || situation == Situation.Coasting))
            {
                Add(record, MissionEventKind.SurfaceLiftOff, now, vehicle, null, now - record.LandedAt, double.NaN, double.NaN);
            }
            else if ((situation == Situation.Splashed || situation == Situation.Landed) && !airless)
            {
                record.Progress = MissionProgress.Ended;
                record.EndTime = now;
                EntryRecord entry = vehicle.Entry;
                SurfaceKind surface = touchdown?.Surface ?? SurfaceKind.Land;
                record.SplashLimit = touchdown == null ? double.NaN : surface == SurfaceKind.Water ? touchdown.HullHardSpeed : touchdown.HullDestructionSpeed;
                GeodeticCoordinate where = _frames.ToGeodetic(vehicle.ReferenceBody, vehicle.Position, now);
                record.Events.Add(new MissionEvent(MissionEventKind.Splashdown, now, vehicle.ReferenceBody, null, touchdown?.SinkRate ?? double.NaN,
                    entry.PeakAcceleration, entry.PeakFlux, where.Latitude, where.Longitude, surface));
            }
        }

        void Burns(MissionRecord record, VehicleState vehicle, double now, bool landing)
        {
            double thrust = Thrust(vehicle);
            Vector3d sensed = vehicle.SensedDeltaV;
            if (record.Burning)
            {
                record.BurnUsed += (sensed - record.SensedLast).Magnitude;
            }

            record.SensedLast = sensed;
            if (thrust > 0)
            {
                if (!record.Burning)
                {
                    record.Burning = true;
                    record.BurnStart = now;
                    record.BurnUsed = 0;
                    record.BurnPlanned = double.NaN;
                    record.BurnEstimate = double.NaN;
                    record.BurnStages.Clear();
                    record.BurnStageMark = -1;
                }

                record.LastThrust = now;
                record.BurnProgram = vehicle.Program.Active;
                NodeBurnRecord burn = vehicle.BurnRecord;
                if (double.IsNaN(record.BurnPlanned) && burn.IsSet && burn.StartTime >= record.BurnStart - BurnGap && vehicle.FlightPlan.TryGet(burn.NodeId, out var node))
                {
                    record.BurnPlanned = node.DeltaVMagnitude;
                }

                // The program's own prediction (UX gate B9 `est.`): its first converged guidance solution in this burn — the Δv flown so
                // far plus the velocity-to-go then. A node burn is planned by its node, not estimated.
                PoweredGuidanceMemory guidance = vehicle.Program.Guidance;
                if (double.IsNaN(record.BurnEstimate) && double.IsNaN(record.BurnPlanned) && Guided(record.BurnProgram) && guidance.HasConverged
                    && guidance.CycleTime >= record.BurnStart)
                {
                    record.BurnEstimate = record.BurnUsed + guidance.VelocityToGo.Magnitude;
                }

                if (vehicle.CurrentStage != record.BurnStageMark)
                {
                    // The stages flying the burn: read at its start and after each staging inside it.
                    record.BurnStageMark = vehicle.CurrentStage;
                    _facts.AddBurningStages(vehicle, record.BurnStages);
                }

                return;
            }

            // Ended: a gap without thrust (a staging gap inside a burn is shorter; on rails it is seen at the next physics step), down on
            // the ground, or the program that flew it let go (EXEC done: the leg closes at its cut-off, not a gap later — the record and a
            // log line written at cut-off agree).
            bool released = record.BurnProgram != FlightProgramId.None && vehicle.Program.Active != record.BurnProgram;
            if (!record.Burning || now - record.LastThrust < BurnGap && !landing && !released)
            {
                return;
            }

            record.Burning = false;
            string leg = _rules.Classify(record.Progress, Facts(vehicle, record.BurnProgram, now), out MissionProgress next);
            record.Progress = next;
            double used = record.BurnUsed;
            MissionLegTotal total = record.Leg(leg);
            total.Used += used;
            total.Planned += double.IsNaN(record.BurnPlanned) ? 0 : record.BurnPlanned;
            total.Estimated += double.IsNaN(record.BurnEstimate) ? 0 : record.BurnEstimate;
            total.Burns++;
            for (int i = 0; i < record.BurnStages.Count; i++)
            {
                if (!total.Stages.Contains(record.BurnStages[i]))
                {
                    total.Stages.Add(record.BurnStages[i]);
                }
            }

            record.DeltaVLeft = _facts.TotalDeltaV(vehicle.Id);
            Add(record, MissionEventKind.BurnCompleted, record.LastThrust, vehicle, leg, used, record.BurnPlanned, record.LastThrust - record.BurnStart);
        }

        /// <summary>
        /// The programs whose first converged guidance predicts their whole burn (ASCENT, lunar ASCENT). DESCENT's guidance predicts its
        /// braking only (the approach and the landing come after), so its PLANNED is omitted rather than shown short (UX gate leftover, S6 T6:
        /// `est.` +303 m/s).
        /// </summary>
        static bool Guided(FlightProgramId program) => program == FlightProgramId.Ascent || program == FlightProgramId.SurfaceAscent;

        /// <summary>The leg rules' facts about the vehicle's path now.</summary>
        BurnFacts Facts(VehicleState vehicle, FlightProgramId program, double now)
        {
            BodyId body = vehicle.ReferenceBody;
            CelestialBodyDefinition definition = _bodies.Get(body);
            double mu = definition.GravitationalParameter;
            double energy = 0.5 * vehicle.Velocity.SqrMagnitude - mu / vehicle.Position.Magnitude;
            Apsides(vehicle, mu, out _, out double apoapsis, now);
            return new BurnFacts(definition.Parent != BodyId.None && _bodies.Get(definition.Parent).Atmosphere.Entry.Exists, program,
                energy < 0, energy < 0 ? apoapsis : double.PositiveInfinity, ChildDistance(body));
        }

        void Interface(MissionRecord record, VehicleState vehicle, double now)
        {
            EntryCorridor corridor = _bodies.Get(vehicle.ReferenceBody).Atmosphere.Entry;
            if (record.Interfaced || !corridor.Exists || record.Progress == MissionProgress.Ascent || record.Progress == MissionProgress.Pad)
            {
                return;
            }

            // Crossed inbound: from above the interface (or first seen on it, placed there) to at or below it, descending.
            double radius = _bodies.Get(vehicle.ReferenceBody).Radius + corridor.InterfaceAltitude;
            bool crossed = double.IsNaN(record.LastRadius) || record.LastRadius > radius || record.LastBody != vehicle.ReferenceBody;
            if (crossed && vehicle.Position.Magnitude <= radius && Vector3d.Dot(vehicle.Position, vehicle.Velocity) < 0)
            {
                record.Interfaced = true;
                record.Progress = MissionProgress.Entry;
                double speed = vehicle.Velocity.Magnitude;
                Add(record, MissionEventKind.EntryInterface, now, vehicle, null, speed,
                    System.Math.Asin(MathD.Clamp(Vector3d.Dot(vehicle.Position.Normalized, vehicle.Velocity / speed), -1, 1)), double.NaN);
            }
        }

        void Chutes(MissionRecord record, VehicleState vehicle, double now)
        {
            int count = _chutes.Read(vehicle.Id, _sets, out _);
            int out_ = 0;
            for (int i = 0; i < count; i++)
            {
                out_ += _sets[i].State != ParachuteCanopyState.Packed ? 1 : 0;
            }

            for (; record.ChuteSetsOut < out_; record.ChuteSetsOut++)
            {
                GeodeticCoordinate where = _frames.ToGeodetic(vehicle.ReferenceBody, vehicle.Position, now);
                double air = (vehicle.Velocity - _frames.RotationVelocityAt(vehicle.ReferenceBody, vehicle.Position)).Magnitude;
                Add(record, record.ChuteSetsOut == 0 ? MissionEventKind.Drogues : MissionEventKind.Mains, now, vehicle, null, where.Altitude, air, double.NaN);
            }
        }

        void Add(MissionRecord record, MissionEventKind kind, double time, VehicleState vehicle, string leg, double value1, double value2, double value3)
        {
            GeodeticCoordinate where = _frames.ToGeodetic(vehicle.ReferenceBody, vehicle.Position, time);
            record.Events.Add(new MissionEvent(kind, time, vehicle.ReferenceBody, leg, value1, value2, value3, where.Latitude, where.Longitude, SurfaceKind.Land));
        }

        /// <summary>The landing's distance from the vehicle's target site on the body (great circle at the datum), m; NaN without one.</summary>
        double SiteDistance(VehicleState vehicle, double now)
        {
            PlanTarget target = vehicle.Target;
            if (!target.IsSite || target.Body != vehicle.ReferenceBody)
            {
                return double.NaN;
            }

            Vector3d site = _frames.SurfacePosition(target.Body, new GeodeticCoordinate(target.Latitude, target.Longitude, 0), now);
            return Vector3d.Angle(site, vehicle.Position) * _bodies.Get(target.Body).Radius;
        }

        /// <summary>The distance of the first body orbiting <paramref name="body"/> (its moon), m; +∞ without one.</summary>
        double ChildDistance(BodyId body)
        {
            IReadOnlyList<BodyId> children = _bodies.ChildrenOf(body);
            return children.Count > 0 ? _bodies.Get(children[0]).Orbit.SemiMajorAxis : double.PositiveInfinity;
        }

        static double Thrust(VehicleState vehicle)
        {
            double thrust = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                List<IPartModuleState> modules = vehicle.Parts[i].Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is EngineModuleState engine)
                    {
                        thrust += engine.CurrentThrust;
                    }
                }
            }

            return thrust;
        }

        /// <summary>The conic's apsis radii through the one orbit-math home (S5 T9, review C8).</summary>
        void Apsides(VehicleState vehicle, double mu, out double periapsis, out double apoapsis, double time)
        {
            OrbitalElements elements = _orbits.ElementsFromState(vehicle.State, mu, time);
            periapsis = _orbits.PeriapsisRadius(elements);
            apoapsis = _orbits.ApoapsisRadius(elements);
        }
    }
}

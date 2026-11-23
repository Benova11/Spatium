using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// CUT-OFF (brief §A step 6; UX §6.2 "(CIRCULARISE)"): the engines spool down; once the departing stage gives no thrust the program
    /// proposes the circularisation at apoapsis as a plan node — prograde Δv = √(μ/r_a) − v_a on the conic flown (19.5 m/s for 15 × 100 km)
    /// — and completes (<see cref="ProgramReport.Value1"/> the Δv used since lift-off, <see cref="ProgramReport.Value2"/> the node's Δv,
    /// <see cref="ProgramReport.NodeId"/> the node). EXEC flies it; the player decides.
    /// </summary>
    public sealed class SurfaceCutOffPhase : ISurfaceAscentPhase
    {
        readonly ILiftOffStage _stage;
        readonly IFlightPlanEditor _plans;
        readonly IOrbitMath _orbits;
        readonly IBodyCatalog _bodies;

        public SurfaceCutOffPhase(ILiftOffStage stage, IFlightPlanEditor plans, IOrbitMath orbits, IBodyCatalog bodies)
        {
            _stage = stage;
            _plans = plans;
            _orbits = orbits;
            _bodies = bodies;
        }

        public ProgramPhase Phase => ProgramPhase.SurfaceCutOff;

        public void Enter(in SurfaceAscentStep step, ref SurfaceAscentMemory memory)
        {
        }

        public bool Step(in SurfaceAscentStep step, ref SurfaceAscentMemory memory, out ControlInput command)
        {
            IVehicleReader vehicle = step.Vehicle;
            command = step.Input.Commanded(0.0, AttitudeMode.HoldDirection, Vector3d.Zero).HoldingActively();
            if (_stage.Read(vehicle, memory.ReleaseActivation, memory.IgnitionActivation).Thrust > 0)
            {
                return false;
            }

            double mu = _bodies.Get(vehicle.ReferenceBody).GravitationalParameter;
            StateVector state = vehicle.State;
            double toApoapsis = _orbits.TimeToApoapsis(state, mu);
            StateVector apoapsis = _orbits.Propagate(state, mu, toApoapsis);
            double ra = apoapsis.Position.Magnitude;
            double circularise = System.Math.Sqrt(mu / ra) - apoapsis.Velocity.Magnitude;
            PlanEditResult added = _plans.Add(vehicle.Id, step.Now + toApoapsis);
            if (added.NodeId > 0)
            {
                _plans.SetComponents(vehicle.Id, added.NodeId, circularise, 0, 0);
            }

            step.Program.Release(ProgramOutcome.Completed,
                new ProgramReport(FlightProgramId.SurfaceAscent, added.NodeId, memory.DeltaVUsed, circularise, Vector3d.Zero));
            return false;
        }
    }

    /// <summary>
    /// ASCENT from an airless surface (M5 brief §A; UX §6.2): LIFT-OFF → RISE → PITCH → GUIDED → CUT-OFF, each a strategy in the program's
    /// phase table (as DESCENT's). Pure: its memory is <see cref="FlightProgramState.SurfaceAscent"/> and the guidance's
    /// <see cref="FlightProgramState.Guidance"/>. The engage checks: landed, on an airless body, a departing stage (a release followed
    /// by an ignition, or an ignition), attitude control, and the departing stage's T/W at full over the release T/W.
    /// </summary>
    public sealed class SurfaceAscentProgram : IFlightProgram
    {
        static readonly ProgramPhase[] Order =
        {
            ProgramPhase.SurfaceLiftOff, ProgramPhase.SurfaceRise, ProgramPhase.SurfacePitch, ProgramPhase.SurfaceGuided, ProgramPhase.SurfaceCutOff,
        };

        readonly ILiftOffStage _stage;
        readonly IBodyCatalog _bodies;
        readonly IAttitudeAuthority _authority;
        readonly IDepartingStage _departing;
        readonly ProgramPhaseTable<ISurfaceAscentPhase> _phases;
        readonly StagingSettings _settings;
        readonly SurfaceAscentSettings _ascent;

        public SurfaceAscentProgram(ILiftOffStage stage, IBodyCatalog bodies, IAttitudeAuthority authority, IDepartingStage departing,
            IReadOnlyList<ISurfaceAscentPhase> phases, StagingSettings settings, SurfaceAscentSettings ascent)
        {
            _ascent = ascent;
            _stage = stage;
            _bodies = bodies;
            _authority = authority;
            _departing = departing;
            _phases = new ProgramPhaseTable<ISurfaceAscentPhase>(Order, phases);
            _settings = settings;
        }

        public FlightProgramId Id => FlightProgramId.SurfaceAscent;

        public IReadOnlyList<ProgramPhase> Phases => _phases.Sequence;

        public ProgramRefusal Availability(IVehicleReader vehicle, in ControlInput input)
        {
            if (vehicle.Situation != Situation.Landed)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NotLanded);
            }

            CelestialBodyDefinition body = _bodies.Get(vehicle.ReferenceBody);
            if (body.Atmosphere.HasAtmosphere)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NotAirless, double.NaN, double.NaN, vehicle.ReferenceBody);
            }

            LiftOffStage stage = _stage.Plan(vehicle);
            if (!stage.Exists)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NoAscentStage);
            }

            if (!_authority.HasAuthority(vehicle.Id))
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NoAttitudeControl);
            }

            double thrustToWeight = _departing.ThrustToWeight(vehicle.Id, stage.ReleaseActivation, stage.Summary.Thrust);
            return thrustToWeight < _settings.ReleaseThrustToWeight
                ? ProgramRefusal.Of(ProgramRefusalKind.ThrustToWeightLow, thrustToWeight, _settings.ReleaseThrustToWeight, vehicle.ReferenceBody)
                : ProgramRefusal.None;
        }

        public ProgramStatus Status(IVehicleReader vehicle, IFlightProgramReader program)
        {
            SurfaceAscentMemory memory = program.SurfaceAscent;
            if (memory.Phase == ProgramPhase.SurfaceLiftOff || memory.Phase == ProgramPhase.None)
            {
                return ProgramStatus.Running(Id, ProgramState.Active, ProgramPhase.SurfaceLiftOff, ProgramStatusKind.LiftOff, memory.ThrustToWeight,
                    _settings.ReleaseThrustToWeight, double.NaN, memory.WantsIgnition ? -1 : memory.IgnitionActivation);
            }

            PoweredGuidanceMemory guidance = program.Guidance;
            bool idle = guidance.Status == PoweredGuidanceStatus.Idle;
            return ProgramStatus.Running(Id, ProgramState.Active, memory.Phase, ProgramStatusKind.Climbing,
                idle ? double.NaN : guidance.TimeToGo, idle ? double.NaN : guidance.VelocityToGo.Magnitude, _ascent.ApoapsisAltitude,
                (int)System.Math.Round(_ascent.InsertionAltitude));
        }

        public ControlInput Step(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, in StepContext context)
        {
            var step = new SurfaceAscentStep(vehicle, in input, program, in context);
            SurfaceAscentMemory memory = program.SurfaceAscent;
            if (memory.Phase == ProgramPhase.None)
            {
                memory.Phase = ProgramPhase.SurfaceLiftOff;
                _phases.Get(memory.Phase).Enter(in step, ref memory);
            }

            Vector3d sensed = vehicle.SensedDeltaV;
            memory.DeltaVUsed += (sensed - memory.SensedLast).Magnitude;
            memory.SensedLast = sensed;
            if (_phases.Get(memory.Phase).Step(in step, ref memory, out ControlInput command) && program.Engaged)
            {
                memory.Phase = _phases.Next(memory.Phase);
                _phases.Get(memory.Phase).Enter(in step, ref memory);
            }

            if (program.Engaged)
            {
                program.SurfaceAscent = memory;
            }

            return command;
        }
    }
}

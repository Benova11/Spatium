using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// LIFT-OFF (M5 brief §A step 1, finding 2; UX §6.2) through the staging rules' surface lift-off (<see cref="StagingRules"/>, S5 T1): one
    /// program stage request (<see cref="StageRequestSource.Program"/>) at full throttle, the vertical held — the rules light the departing
    /// stage's engines with the stage below attached and fire the release themselves once their thrust reaches
    /// <see cref="StagingSettings.ReleaseThrustToWeight"/> × the departing stage's weight, then take the ignition's own turn. The program's
    /// needs are kept as state for the UI (<see cref="SurfaceAscentMemory.WantsIgnition"/>, <see cref="SurfaceAscentMemory.WantsRelease"/>,
    /// the T/W now); it never fires a stage itself beyond that request. A vehicle standing on its own stage asks for its ignition the same way.
    /// </summary>
    public sealed class SurfaceLiftOffPhase : ISurfaceAscentPhase
    {
        readonly ILiftOffStage _stage;
        readonly IAscentPlaneRule _plane;
        readonly IBodyCatalog _bodies;
        readonly StagingSettings _staging;

        public SurfaceLiftOffPhase(ILiftOffStage stage, IAscentPlaneRule plane, IBodyCatalog bodies, StagingSettings staging)
        {
            _stage = stage;
            _plane = plane;
            _bodies = bodies;
            _staging = staging;
        }

        public ProgramPhase Phase => ProgramPhase.SurfaceLiftOff;

        public void Enter(in SurfaceAscentStep step, ref SurfaceAscentMemory memory)
        {
            IVehicleReader vehicle = step.Vehicle;
            LiftOffStage plan = _stage.Plan(vehicle);
            memory.Body = vehicle.ReferenceBody;
            memory.ReleaseActivation = plan.ReleaseActivation;
            memory.IgnitionActivation = plan.IgnitionActivation;
            memory.DepartingMass = plan.Summary.MassAtIgnition;
            memory.PlaneNormal = _plane.PlaneNormal(vehicle.ReferenceBody, vehicle.Position, step.Now);
            memory.IgnitionTime = double.NaN;
            memory.ReleaseTime = double.NaN;
            memory.CutOffTime = double.NaN;
            memory.SensedLast = vehicle.SensedDeltaV;
        }

        public bool Step(in SurfaceAscentStep step, ref SurfaceAscentMemory memory, out ControlInput command)
        {
            IVehicleReader vehicle = step.Vehicle;
            LiftOffStage stage = _stage.Read(vehicle, memory.ReleaseActivation, memory.IgnitionActivation);
            bool attached = memory.ReleaseActivation >= 0 && vehicle.CurrentStage <= memory.ReleaseActivation;
            double mass = attached ? memory.DepartingMass : vehicle.Mass;
            double gravity = _bodies.Get(vehicle.ReferenceBody).GravitationalParameter / vehicle.Position.SqrMagnitude;
            memory.ThrustToWeight = stage.Thrust / (mass * gravity);
            memory.WantsIgnition = !stage.Lit && vehicle.CurrentStage <= memory.IgnitionActivation;
            memory.WantsRelease = attached && stage.Lit && memory.ThrustToWeight >= _staging.ReleaseThrustToWeight;
            if (stage.Lit && double.IsNaN(memory.IgnitionTime))
            {
                memory.IgnitionTime = step.Now;
            }

            command = step.Input.Commanded(1.0, AttitudeMode.HoldDirection, vehicle.Position.Normalized).HoldingActively().StagedByProgram();
            if (memory.WantsIgnition)
            {
                // The one request: the staging rules light the departing engines (ahead of their turn when a release comes first).
                command = command.WithStageRequestCount(vehicle.LastStageRequestCount + 1).StagedByProgram();
            }

            if (vehicle.CurrentStage > memory.IgnitionActivation && stage.Lit)
            {
                memory.WantsIgnition = false;
                memory.WantsRelease = false;
                memory.ReleaseTime = step.Now;
                return true;
            }

            return false;
        }
    }

    /// <summary>
    /// RISE (brief §A step 2): straight up at full thrust for <see cref="SurfaceAscentSettings.RiseTime"/> after the release (clears the
    /// stage below; 305 m and 61 m/s at T/W 4.7 lunar g), the guidance cycling meanwhile so it has converged before the pitch-over
    /// (brief §A step 3: never steer on an unconverged solution).
    /// </summary>
    public sealed class SurfaceRisePhase : ISurfaceAscentPhase
    {
        readonly ISurfaceAscentGuidance _guidance;
        readonly SurfaceAscentSettings _settings;

        public SurfaceRisePhase(ISurfaceAscentGuidance guidance, SurfaceAscentSettings settings)
        {
            _guidance = guidance;
            _settings = settings;
        }

        public ProgramPhase Phase => ProgramPhase.SurfaceRise;

        public void Enter(in SurfaceAscentStep step, ref SurfaceAscentMemory memory) => step.Program.Guidance = default;

        public bool Step(in SurfaceAscentStep step, ref SurfaceAscentMemory memory, out ControlInput command)
        {
            IVehicleReader vehicle = step.Vehicle;
            step.Program.Guidance = _guidance.Cycle(vehicle, step.Program.Guidance, in memory, step.Now);
            command = step.Input.Commanded(1.0, AttitudeMode.HoldDirection, vehicle.Position.Normalized).HoldingActively();
            return step.Now - memory.ReleaseTime >= _settings.RiseTime;
        }
    }

    /// <summary>
    /// PITCH (brief §A step 3): the converged solution's thrust direction commanded (vertical until it has converged); GUIDED once the nose
    /// is within <see cref="SurfaceAscentSettings.PitchAlignment"/> of it. Unconverged past the tuning's timeout, the program lets go
    /// (<see cref="ProgramOutcome.GuidanceDidNotConverge"/>) with the engine running.
    /// </summary>
    public sealed class SurfacePitchPhase : ISurfaceAscentPhase
    {
        readonly ISurfaceAscentGuidance _guidance;
        readonly SurfaceAscentSettings _settings;

        public SurfacePitchPhase(ISurfaceAscentGuidance guidance, SurfaceAscentSettings settings)
        {
            _guidance = guidance;
            _settings = settings;
        }

        public ProgramPhase Phase => ProgramPhase.SurfacePitch;

        public void Enter(in SurfaceAscentStep step, ref SurfaceAscentMemory memory)
        {
        }

        public bool Step(in SurfaceAscentStep step, ref SurfaceAscentMemory memory, out ControlInput command)
        {
            IVehicleReader vehicle = step.Vehicle;
            PoweredGuidanceMemory solution = _guidance.Cycle(vehicle, step.Program.Guidance, in memory, step.Now);
            step.Program.Guidance = solution;
            bool converged = _guidance.IsConverged(in solution);
            Vector3d direction = converged ? _guidance.Steering(in solution, step.Now) : vehicle.Position.Normalized;
            command = step.Input.Commanded(1.0, AttitudeMode.HoldDirection, direction).HoldingActively();
            if (!converged && step.Now - memory.ReleaseTime > _settings.RiseTime + _settings.Tuning.ConvergenceTimeout)
            {
                step.Program.Release(ProgramOutcome.GuidanceDidNotConverge, ProgramReport.Of(FlightProgramId.SurfaceAscent, memory.DeltaVUsed));
                return false;
            }

            return converged && Vector3d.Angle(vehicle.Attitude.Rotate(Vector3d.UnitZ), direction) <= _settings.PitchAlignment;
        }
    }

    /// <summary>GUIDED (brief §A steps 4–5): the solution flown to the terminal freeze and cut off inside the step.</summary>
    public sealed class SurfaceGuidedPhase : ISurfaceAscentPhase
    {
        readonly ISurfaceAscentGuidance _guidance;

        public SurfaceGuidedPhase(ISurfaceAscentGuidance guidance)
        {
            _guidance = guidance;
        }

        public ProgramPhase Phase => ProgramPhase.SurfaceGuided;

        public void Enter(in SurfaceAscentStep step, ref SurfaceAscentMemory memory)
        {
        }

        public bool Step(in SurfaceAscentStep step, ref SurfaceAscentMemory memory, out ControlInput command)
        {
            IVehicleReader vehicle = step.Vehicle;
            PoweredGuidanceMemory solution = _guidance.Cycle(vehicle, step.Program.Guidance, in memory, step.Now);
            Vector3d direction = _guidance.Steering(in solution, step.Now);
            command = step.Input.Commanded(1.0, AttitudeMode.HoldDirection, direction).HoldingActively();
            double cut = _guidance.CutOffTime(vehicle, in solution, 1.0, step.Context);
            if (!double.IsNaN(cut))
            {
                solution.Status = PoweredGuidanceStatus.CutOff;
                memory.CutOffTime = cut;
                command = command.WithShutdownAt(cut);
            }

            step.Program.Guidance = solution;
            return !double.IsNaN(cut);
        }
    }
}

using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IAscentInsertion"/> (flight-dynamics brief §A, "Near cut-off" and "Staging inside the burn"):
    /// <list type="bullet">
    /// <item>The burn plan is the vehicle's propulsive stages from <see cref="IStageStack"/> (vacuum thrust and exhaust
    /// velocity at full limited throttle, mass at ignition and at burnout), only those lit at or before the payload marker
    /// (<see cref="IVehicleReader.AscentStageLimit"/>), each later one after a gap of the separation-to-ignition delay (one fixed step
    /// per activation between them) plus half its engines' spool time (the thrust ramps up linearly, so it loses half the spool's
    /// impulse).</item>
    /// <item>The target: circular at the program's altitude over the reference body (μ and radius from the catalog), in the plane the
    /// program took at lift-off (<see cref="LaunchPlane"/>: the site and the inertial launch azimuth; the astrodynamics review: r × v
    /// frozen at the hand-over after an air-relative gravity turn put due-east ascents at i = 28.62–28.72° instead of 28.5°).</item>
    /// <item>The first step with thrust after the hand-over starts the burn; each later one runs a corrector cycle, the
    /// first after a gap as an ignition (two converged cycles again). Without thrust (a staging gap), and once frozen, only
    /// the sensed Δv is taken off v_go and the last solution's steering is held.</item>
    /// <item>Cut-off once frozen, inside the step (the in-step cut-off EXEC uses, brief §B; the astrodynamics review: a cut at a
    /// step's start overshot by up to a·dt = 0.78 m/s at 4 g): <see cref="Propulsion.ICutOffForecast"/> places it so that the step's
    /// share and the spool-down give the v_go along the thrust; v_go behind the thrust direction (overshoot) cuts at once.</item>
    /// <item>Gives up: unconverged <see cref="GuidanceTuning.ConvergenceTimeout"/> after the hand-over or an ignition
    /// (<see cref="ProgramOutcome.GuidanceDidNotConverge"/>); converged, Direct, on the last stage up to the marker, and that
    /// stage short of |v_go| for the same timeout — with a jettison the ascent will still fire ahead (a fairing the plan carries to
    /// burnout), short even as if it went at once (<see cref="BurnPlan.Capacity(BurnStage[], int, double, double)"/>) —
    /// (<see cref="ProgramOutcome.InsufficientDeltaV"/>; the shortfall reported counts it carried until the jettison altitude is reached).</item>
    /// </list>
    /// Allocation-free once warm (the stage buffers grow, never truncate); one thread.
    /// </summary>
    public sealed class AscentInsertion : IAscentInsertion
    {
        readonly IPoweredGuidance _guidance;
        readonly IStageStack _stages;
        readonly IBodyCatalog _bodies;
        readonly Propulsion.ICutOffForecast _cutOff;
        readonly IBodyFrames _frames;
        StageSummary[] _summaries = new StageSummary[8];
        BurnStage[] _plan = new BurnStage[8];
        int _planCount;

        public AscentInsertion(IPoweredGuidance guidance, IStageStack stages, IBodyCatalog bodies, Propulsion.ICutOffForecast cutOff, IBodyFrames frames)
        {
            _frames = frames;
            _guidance = guidance;
            _stages = stages;
            _bodies = bodies;
            _cutOff = cutOff;
        }

        public InsertionStep Step(IVehicleReader vehicle, AscentParameters parameters, in PoweredGuidanceMemory memory, in Simulation.StepContext context,
            double throttle, double thrustAcceleration)
        {
            double time = context.Time;
            if (memory.Status == PoweredGuidanceStatus.CutOff)
            {
                return new InsertionStep(in memory, false, Vector3d.Zero);
            }

            bool thrusting = thrustAcceleration > 0;
            if (memory.Status == PoweredGuidanceStatus.Idle && !thrusting)
            {
                return new InsertionStep(in memory, false, Vector3d.Zero);
            }

            PoweredTarget target = Target(vehicle.ReferenceBody, parameters, in memory);
            var navigation = new NavigationState(vehicle.ReferenceBody, time, vehicle.Position, vehicle.Velocity, vehicle.SensedDeltaV);
            PoweredGuidanceMemory next;
            if (memory.Status == PoweredGuidanceStatus.Idle)
            {
                next = _guidance.Start(in navigation, in target, _plan, Plan(vehicle, context.DeltaTime), vehicle.CurrentStage);
            }
            else if (!thrusting || memory.Status == PoweredGuidanceStatus.Frozen)
            {
                next = _guidance.Sense(in memory, in navigation);
                next.StageIndex = thrusting ? memory.StageIndex : PoweredGuidanceMemory.Unpowered;
            }
            else
            {
                next = memory.StageIndex == PoweredGuidanceMemory.Unpowered
                    ? _guidance.Ignited(in memory, in target, time, vehicle.CurrentStage)
                    : memory;
                next = _guidance.Cycle(in next, in navigation, in target, _plan, Plan(vehicle, context.DeltaTime));
                next.StageIndex = vehicle.CurrentStage;
            }

            // Once converged, the solution is flown through every re-convergence (after an ignition): never back to prograde.
            next.HasConverged |= _guidance.IsConverged(in next, in target);
            bool steers = next.HasConverged;
            Vector3d direction = steers ? _guidance.Steering(in next, time) : Vector3d.Zero;
            if (thrusting && next.Status == PoweredGuidanceStatus.Frozen)
            {
                double along = Vector3d.Dot(next.VelocityToGo, direction);
                double shutdown = along <= 0 ? time : double.NaN;
                if (along > 0)
                {
                    Propulsion.CutOffPlan plan = _cutOff.Plan(vehicle.Id, throttle, time, context.DeltaTime, along);
                    shutdown = plan.CutsInStep ? time + plan.Fraction * context.DeltaTime : double.NaN;
                }

                if (!double.IsNaN(shutdown))
                {
                    next.Status = PoweredGuidanceStatus.CutOff;
                    return new InsertionStep(in next, steers, direction, shutdown, ProgramOutcome.None, 0.0);
                }
            }

            ProgramOutcome verdict = ProgramOutcome.None;
            double shortfall = 0.0;
            if (thrusting && !next.HasConverged && next.Status == PoweredGuidanceStatus.Active
                && time - next.ConvergingSince > parameters.Tuning.ConvergenceTimeout)
            {
                verdict = ProgramOutcome.GuidanceDidNotConverge;
            }
            else if (next.HasConverged && next.Mode == InsertionMode.Direct && next.Status != PoweredGuidanceStatus.Frozen && _planCount == 1)
            {
                // On the last stage only, and only when it stays short (a transient v_go after a re-convergence is not a verdict). The plan
                // carries every part still attached to burnout, so while a jettison the ascent will still fire lies ahead (a fairing, dropped
                // above the jettison altitude mid-burn) the capacity is judged without that mass. When it goes is not known exactly here (it
                // waits on altitude and dynamic pressure), so the verdict uses the bound that refuses least: as if it went this step. A design
                // short even of that cannot make it (gate-4 S1). S7 T1: the autopilot spike's design #4 at 12.27 t was refused "24 m/s short"
                // before its 3.4 t fairing went, which gives 240 m/s; it reaches orbit.
                StageActivation pending = _stages.Next(vehicle.Id);
                double shed = pending.IsPureJettison && pending.Index <= vehicle.AscentStageLimit ? pending.DroppedMass : 0.0;
                double capacity = BurnPlan.Capacity(_plan, _planCount, shed, 0.0);
                double need = next.VelocityToGo.Magnitude;
                bool wasShort = next.IsShort;
                next.IsShort = capacity < need;
                next.ShortSince = next.IsShort && !wasShort ? time : next.ShortSince;
                if (next.IsShort && time - next.ShortSince > parameters.Tuning.ConvergenceTimeout)
                {
                    // The figure reported is the best estimate, not the bound (a proof sizes its lighter payload from it): the mass carried
                    // until the climb reaches the jettison altitude at the present rate — to burnout when it is not climbing.
                    verdict = ProgramOutcome.InsufficientDeltaV;
                    shortfall = need - BurnPlan.Capacity(_plan, _planCount, shed, shed > 0 ? TimeToJettison(vehicle, parameters) : 0.0);
                }
            }

            return new InsertionStep(in next, steers, direction, double.NaN, verdict, shortfall);
        }

        /// <summary>
        /// An estimate of how long a pending jettison is still carried, s: the time to climb to the program's jettison altitude at the present
        /// radial speed (0 at or above it; +∞ when not climbing). Up here the dynamic-pressure condition is long met, and the thrust's
        /// vertical share is left out, so it is an estimate — the verdict does not rest on it.
        /// </summary>
        double TimeToJettison(IVehicleReader vehicle, AscentParameters parameters)
        {
            double r = vehicle.Position.Magnitude;
            double below = parameters.JettisonAltitude - (r - _bodies.Get(vehicle.ReferenceBody).Radius);
            if (below <= 0)
            {
                return 0.0;
            }

            double climb = Vector3d.Dot(vehicle.Position, vehicle.Velocity) / r;
            return climb > 0 ? below / climb : double.PositiveInfinity;
        }

        public Vector3d LaunchPlane(IVehicleReader vehicle, AscentParameters parameters, double time)
        {
            BodyId body = vehicle.ReferenceBody;
            CelestialBodyDefinition definition = _bodies.Get(body);
            Vector3d r = vehicle.Position;
            QuaternionD local = _frames.LocalFrameToInertial(body, _frames.ToGeodetic(body, r, time), time);
            Vector3d east = local.Rotate(Vector3d.UnitX), north = local.Rotate(Vector3d.UnitY), up = local.Rotate(Vector3d.UnitZ);
            double rotation = Vector3d.Dot(_frames.RotationVelocityAt(body, r), east);
            double orbital = System.Math.Sqrt(definition.GravitationalParameter / (definition.Radius + parameters.TargetAltitude));
            return LaunchAzimuth.PlaneNormal(up, east, north, LaunchAzimuth.Inertial(parameters.LaunchAzimuth, rotation, orbital));
        }

        /// <summary>The target: circular at the program's altitude, in the plane taken at lift-off when there is one (else r × v at the start).</summary>
        PoweredTarget Target(BodyId body, AscentParameters parameters, in PoweredGuidanceMemory memory)
        {
            CelestialBodyDefinition definition = _bodies.Get(body);
            PoweredTarget target = new PoweredTarget(
                radius: definition.Radius + parameters.TargetAltitude,
                gravitationalParameter: definition.GravitationalParameter,
                mode: parameters.InsertionMode,
                safeRadius: definition.Radius + parameters.SafeAltitude,
                maxAcceleration: parameters.MaxAcceleration,
                convergenceTolerance: parameters.ConvergenceTolerance,
                convergedCycles: parameters.ConvergedCycles,
                freezeTime: parameters.FreezeTime,
                tuning: parameters.Tuning);
            return memory.PlaneNormal.SqrMagnitude > 0 ? target.InPlane(memory.PlaneNormal) : target;
        }

        /// <summary>
        /// The stages the burn may use, in firing order, up to the payload marker; returns how many. A later stage's gap is the
        /// separation-to-ignition delay plus half its spool: the program asks for one activation per fixed step once the stage
        /// before is spent (the step that sees no thrust asks for the next), so the delay is (its activation − the last one fired
        /// before it) steps of <paramref name="step"/> s (LV-9 measured: 0.04 s at both stagings); the thrust then ramps up linearly,
        /// losing half the spool's impulse.
        /// </summary>
        int Plan(IVehicleReader vehicle, double step)
        {
            int summaries = _stages.Compute(vehicle.Id, _summaries);
            while (summaries == _summaries.Length)
            {
                _summaries = new StageSummary[_summaries.Length * 2];
                _plan = new BurnStage[_summaries.Length];
                summaries = _stages.Compute(vehicle.Id, _summaries);
            }

            int count = 0;
            int previousActivation = vehicle.CurrentStage - 1;
            for (int k = 0; k < summaries; k++)
            {
                StageSummary stage = _summaries[k];
                if (!stage.Burning && stage.Activation > vehicle.AscentStageLimit)
                {
                    break;
                }

                if (!stage.CanFire || !(stage.Thrust > 0) || !(stage.MassFlow > 0))
                {
                    continue;
                }

                double delay = System.Math.Max(1, stage.Activation - previousActivation) * step;
                _plan[count++] = new BurnStage(stage.Thrust, stage.ExhaustVelocity, stage.MassAtIgnition, stage.MassAtIgnition - stage.MassAtBurnout,
                    stage.Burning ? 0.0 : delay + 0.5 * stage.SpoolTime);
                previousActivation = System.Math.Max(previousActivation, stage.Activation);
            }

            _planCount = count;
            return count;
        }
    }
}

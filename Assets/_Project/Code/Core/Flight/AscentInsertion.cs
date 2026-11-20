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
    /// (<see cref="IVehicleReader.AscentStageLimit"/>), each later one after a gap of half its engines' spool time (the thrust
    /// ramps up linearly, so it loses half the spool's impulse).</item>
    /// <item>The target: circular at the program's altitude over the reference body (μ and radius from the catalog).</item>
    /// <item>The first step with thrust after the hand-over starts the burn; each later one runs a corrector cycle, the
    /// first after a gap as an ignition (two converged cycles again). Without thrust (a staging gap), and once frozen, only
    /// the sensed Δv is taken off v_go and the last solution's steering is held.</item>
    /// <item>Cut-off once frozen, inside the step (the in-step cut-off EXEC uses, brief §B; the astrodynamics review: a cut at a
    /// step's start overshot by up to a·dt = 0.78 m/s at 4 g): <see cref="Propulsion.ICutOffForecast"/> places it so that the step's
    /// share and the spool-down give the v_go along the thrust; v_go behind the thrust direction (overshoot) cuts at once.</item>
    /// <item>Gives up: unconverged <see cref="GuidanceTuning.ConvergenceTimeout"/> after the hand-over or an ignition
    /// (<see cref="ProgramOutcome.GuidanceDidNotConverge"/>); converged, Direct, on the last stage up to the marker, and that
    /// stage short of |v_go| for the same timeout (<see cref="ProgramOutcome.InsufficientDeltaV"/>).</item>
    /// </list>
    /// Allocation-free once warm (the stage buffers grow, never truncate); one thread.
    /// </summary>
    public sealed class AscentInsertion : IAscentInsertion
    {
        readonly IPoweredGuidance _guidance;
        readonly IStageStack _stages;
        readonly IBodyCatalog _bodies;
        readonly Propulsion.ICutOffForecast _cutOff;
        StageSummary[] _summaries = new StageSummary[8];
        BurnStage[] _plan = new BurnStage[8];
        int _planCount;

        public AscentInsertion(IPoweredGuidance guidance, IStageStack stages, IBodyCatalog bodies, Propulsion.ICutOffForecast cutOff)
        {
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

            PoweredTarget target = Target(vehicle.ReferenceBody, parameters);
            var navigation = new NavigationState(vehicle.ReferenceBody, time, vehicle.Position, vehicle.Velocity, vehicle.SensedDeltaV);
            PoweredGuidanceMemory next;
            if (memory.Status == PoweredGuidanceStatus.Idle)
            {
                next = _guidance.Start(in navigation, in target, _plan, Plan(vehicle), vehicle.CurrentStage);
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
                next = _guidance.Cycle(in next, in navigation, in target, _plan, Plan(vehicle));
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
                // On the last stage only, and only when it stays short (a transient v_go after a re-convergence is not a verdict).
                double capacity = BurnPlan.Capacity(_plan, _planCount);
                double need = next.VelocityToGo.Magnitude;
                bool wasShort = next.IsShort;
                next.IsShort = capacity < need;
                next.ShortSince = next.IsShort && !wasShort ? time : next.ShortSince;
                if (next.IsShort && time - next.ShortSince > parameters.Tuning.ConvergenceTimeout)
                {
                    verdict = ProgramOutcome.InsufficientDeltaV;
                    shortfall = need - capacity;
                }
            }

            return new InsertionStep(in next, steers, direction, double.NaN, verdict, shortfall);
        }

        PoweredTarget Target(BodyId body, AscentParameters parameters)
        {
            CelestialBodyDefinition definition = _bodies.Get(body);
            return new PoweredTarget(
                radius: definition.Radius + parameters.TargetAltitude,
                gravitationalParameter: definition.GravitationalParameter,
                mode: parameters.InsertionMode,
                safeRadius: definition.Radius + parameters.SafeAltitude,
                maxAcceleration: parameters.MaxAcceleration,
                convergenceTolerance: parameters.ConvergenceTolerance,
                convergedCycles: parameters.ConvergedCycles,
                freezeTime: parameters.FreezeTime,
                tuning: parameters.Tuning);
        }

        /// <summary>The stages the burn may use, in firing order, up to the payload marker; returns how many.</summary>
        int Plan(IVehicleReader vehicle)
        {
            int summaries = _stages.Compute(vehicle.Id, _summaries);
            while (summaries == _summaries.Length)
            {
                _summaries = new StageSummary[_summaries.Length * 2];
                _plan = new BurnStage[_summaries.Length];
                summaries = _stages.Compute(vehicle.Id, _summaries);
            }

            int count = 0;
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

                _plan[count++] = new BurnStage(stage.Thrust, stage.ExhaustVelocity, stage.MassAtIgnition, stage.MassAtIgnition - stage.MassAtBurnout,
                    stage.Burning ? 0.0 : 0.5 * stage.SpoolTime);
            }

            _planCount = count;
            return count;
        }
    }
}

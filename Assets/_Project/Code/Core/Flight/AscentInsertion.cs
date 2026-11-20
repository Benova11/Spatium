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
    /// <item>Cut-off once frozen: |v_go| ≤ the Δv the engines still add as they spool down
    /// (<see cref="VehicleTelemetrySnapshot.ShutdownDeltaV"/>), or v_go behind the thrust direction (overshoot).</item>
    /// </list>
    /// Allocation-free (scratch buffers for the stage list); one thread.
    /// </summary>
    public sealed class AscentInsertion : IAscentInsertion
    {
        const int MaxStages = 8;

        readonly IPoweredGuidance _guidance;
        readonly IStageStack _stages;
        readonly IBodyCatalog _bodies;
        readonly StageSummary[] _summaries = new StageSummary[MaxStages];
        readonly BurnStage[] _plan = new BurnStage[MaxStages];

        public AscentInsertion(IPoweredGuidance guidance, IStageStack stages, IBodyCatalog bodies)
        {
            _guidance = guidance;
            _stages = stages;
            _bodies = bodies;
        }

        public InsertionStep Step(IVehicleReader vehicle, AscentParameters parameters, in PoweredGuidanceMemory memory, double time,
            double thrustAcceleration, double shutdownDeltaV)
        {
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
            if (thrusting && next.Status == PoweredGuidanceStatus.Frozen
                && (next.VelocityToGo.Magnitude <= shutdownDeltaV || Vector3d.Dot(next.VelocityToGo, direction) <= 0))
            {
                next.Status = PoweredGuidanceStatus.CutOff;
            }

            return new InsertionStep(in next, steers, direction);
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
                freezeTime: parameters.FreezeTime);
        }

        /// <summary>The stages the burn may use, in firing order, up to the payload marker; returns how many.</summary>
        int Plan(IVehicleReader vehicle)
        {
            int summaries = _stages.Compute(vehicle.Id, _summaries);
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

            return count;
        }
    }
}

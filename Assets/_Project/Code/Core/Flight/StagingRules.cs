using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IStagingRules"/> and <see cref="IStagingReadout"/> (UX return-and-entry §3), pure and deterministic
    /// (simulation time only; state on <see cref="StagingState"/>):
    /// <list type="number">
    /// <item><b>What the next request does</b> (<see cref="StagingNext"/>): ignite, separate, jettison (a shell, or a drop with nothing
    /// to light after it), release, a pair, a lift-off; the stage it drops, whether that stage is firing and what it still holds.</item>
    /// <item><b>Staging pair:</b> with thrust commanded (the throttle command in effect &gt; 0 — the pilot's, or a program holding a burn
    /// such as EXEC's STAGE) a separation followed by an ignition is one request: the separation now, the ignition at the first step
    /// after it with no engine lit on what is left (the ascent's "stage when no engine is lit" rule; the dropped engines' spool-down
    /// leaves with them). With the throttle at 0 one request does one thing. <b>Lift-off</b> (the vehicle landed) is the same pair
    /// with both halves in one step, so the upper stack never stands unsupported; at throttle 0 on the surface it waits for thrust
    /// (<see cref="StagingNext.NeedsThrust"/>) — a separation alone would drop the upper stack onto the ground.</item>
    /// <item><b>Lock-out:</b> after any activation pilot requests are consumed and ignored for
    /// <see cref="StagingSettings.LockoutFor"/>(spool time of the engines it lit) — max(1 s, spool + 0.5 s).</item>
    /// <item><b>Confirm to drop a firing stage:</b> a request that would separate a stage with a lit engine holding more than
    /// <see cref="StagingSettings.FiringPropellantFraction"/> of its propellant only arms; a second within
    /// <see cref="StagingSettings.ConfirmWindow"/> acts (as a pair if the pair rule holds). The lift-off pair is exempt (the stage
    /// stays on the ground).</item>
    /// </list>
    /// <b>Programs are exempt</b> (<see cref="StageRequestSource.Program"/>, the ascent): their requests fire one activation per step as
    /// before, counted only when one fires, bounded by the payload marker the program keeps (<see cref="IVehicleReader.AscentStageLimit"/>);
    /// they start the lock-out like any activation. EXEC never stages: the SPACE it waits for in STAGE is the pilot's request.
    /// </summary>
    public sealed class StagingRules : IStagingRules, IStagingReadout
    {
        readonly UniverseState _universe;
        readonly IStagingService _staging;
        readonly IStageStack _stack;
        readonly IStageActivations _activations;
        readonly IVehicleModuleQuery _modules;
        readonly StagingSettings _settings;
        readonly StageSummary[] _summaries = new StageSummary[16];

        public StagingRules(UniverseState universe, IStagingService staging, IStageStack stack, IStageActivations activations, IVehicleModuleQuery modules,
            StagingSettings settings)
        {
            _universe = universe;
            _staging = staging;
            _stack = stack;
            _activations = activations;
            _modules = modules;
            _settings = settings;
        }

        public StagingNext Next(VehicleId id) =>
            _universe.TryGetVehicle(id, out VehicleState vehicle) ? Describe(vehicle, vehicle.Commands.Throttle, _universe.Time) : StagingNext.None;

        public void Apply(UniverseState universe, VehicleState vehicle, in ControlInput input, double time)
        {
            StagingState state = vehicle.Staging;
            VehicleCommands commands = vehicle.Commands;
            if (state.ConfirmActivation >= 0 && (time > state.ConfirmUntil || state.ConfirmActivation != vehicle.CurrentStage))
            {
                state.ConfirmActivation = -1;
                state.ConfirmUntil = StagingState.Never;
            }

            if (state.PairActivation >= 0)
            {
                // The pair's ignition, owed since its separation: as soon as nothing is lit on what is left.
                if (state.PairActivation != vehicle.CurrentStage)
                {
                    state.PairActivation = -1;
                }
                else if (!_modules.AnyEngineIgnited(vehicle.Parts))
                {
                    state.PairActivation = -1;
                    Activate(universe, vehicle, time);
                }
            }

            if (input.StageRequestCount <= commands.LastStageRequestCount)
            {
                return;
            }

            if (input.StageSource == StageRequestSource.Program)
            {
                // A program's own staging: one activation per step, counted before activating (a separation inside it hands the
                // consumed count to the new piece) and taken back if nothing fired; beyond the last stage it stays pending, harmlessly.
                if (vehicle.CurrentStage < vehicle.Stages.Count)
                {
                    commands.LastStageRequestCount++;
                    if (!Activate(universe, vehicle, time))
                    {
                        commands.LastStageRequestCount--;
                    }
                }

                return;
            }

            // The pilot's requests are consumed whatever becomes of them: a press ignored in the lock-out never fires later.
            commands.LastStageRequestCount = input.StageRequestCount;
            if (vehicle.CurrentStage >= vehicle.Stages.Count)
            {
                return;
            }

            StagingNext next = Describe(vehicle, input.Throttle, time);
            if (next.Locked || state.PairActivation >= 0 || next.NeedsThrust)
            {
                state.IgnoredAt = time;
                return;
            }

            if (next.NeedsConfirm && !next.ConfirmArmed)
            {
                state.ConfirmActivation = vehicle.CurrentStage;
                state.ConfirmUntil = time + _settings.ConfirmWindow;
                return;
            }

            state.ConfirmActivation = -1;
            state.ConfirmUntil = StagingState.Never;
            if (!Activate(universe, vehicle, time) || next.IgniteStage <= next.Activation)
            {
                return;
            }

            if (next.Kind == StagingKind.LiftOff)
            {
                Activate(universe, vehicle, time);
            }
            else if (next.Kind == StagingKind.Pair)
            {
                state.PairActivation = next.IgniteStage;
            }
        }

        /// <summary>Fires the next activation and starts the lock-out after it; false when nothing fired.</summary>
        bool Activate(UniverseState universe, VehicleState vehicle, double time)
        {
            StageActivation activation = _activations.Describe(vehicle, vehicle.CurrentStage);
            if (!_staging.ActivateNextStage(universe, vehicle))
            {
                return false;
            }

            StagingState state = vehicle.Staging;
            state.LockoutUntil = time + _settings.LockoutFor(activation.Ignites ? activation.IgnitionSpoolTime : 0.0);
            state.LockoutStage = activation.Ignites ? activation.Index : -1;
            return true;
        }

        /// <summary>The next request on <paramref name="vehicle"/> with <paramref name="throttle"/> commanded, at <paramref name="time"/>.</summary>
        StagingNext Describe(VehicleState vehicle, double throttle, double time)
        {
            int index = vehicle.CurrentStage;
            StageActivation next = _activations.Describe(vehicle, index);
            if (next.Index < 0)
            {
                return StagingNext.None;
            }

            StagingState state = vehicle.Staging;
            double lockout = System.Math.Max(0.0, state.LockoutUntil - time);
            double confirm = state.ConfirmActivation == index && time <= state.ConfirmUntil ? state.ConfirmUntil - time : 0.0;
            double since = time - state.IgnoredAt;

            StagingKind kind;
            int ignite = next.Ignites ? index : -1;
            bool needsThrust = false;
            if (!next.Separates)
            {
                kind = next.Releases ? StagingKind.Release : next.Ignites ? StagingKind.Ignite : StagingKind.Activate;
            }
            else if (next.Ignites)
            {
                kind = StagingKind.Pair;
            }
            else
            {
                StageActivation after = _activations.Describe(vehicle, index + 1);
                bool lightsNext = after.Index >= 0 && after.Ignites;
                if (lightsNext && vehicle.Situation == Situation.Landed)
                {
                    kind = StagingKind.LiftOff;
                    ignite = after.Index;
                    needsThrust = !(throttle > 0);
                }
                else if (lightsNext && throttle > 0)
                {
                    kind = StagingKind.Pair;
                    ignite = after.Index;
                }
                else
                {
                    kind = next.DroppedStage < 0 || !LightsLater(vehicle, index + 1) ? StagingKind.Jettison : StagingKind.Separate;
                }
            }

            double deltaV = 0, fraction = 0;
            if (next.DroppedStage >= 0)
            {
                int count = _stack.Compute(vehicle, VacuumStageAmbient.Instance, _summaries);
                for (int i = 0; i < count; i++)
                {
                    if (_summaries[i].Activation == next.DroppedStage)
                    {
                        deltaV = _summaries[i].DeltaV;
                        fraction = _summaries[i].PropellantFraction;
                        break;
                    }
                }
            }

            bool confirmNeeded = next.Separates && next.DropsRunningEngine && fraction > _settings.FiringPropellantFraction && kind != StagingKind.LiftOff;
            return new StagingNext(kind, index, ignite, next.DroppedStage, next.DropsRunningEngine, double.IsInfinity(deltaV) ? 0.0 : deltaV, fraction,
                confirmNeeded, confirm, lockout, lockout > 0 ? state.LockoutStage : -1, needsThrust, next.Releases, since);
        }

        /// <summary>Does any activation from <paramref name="from"/> on light an engine?</summary>
        bool LightsLater(VehicleState vehicle, int from)
        {
            for (int a = from; a < vehicle.Stages.Count; a++)
            {
                if (_activations.Describe(vehicle, a).Ignites)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

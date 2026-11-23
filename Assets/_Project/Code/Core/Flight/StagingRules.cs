using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IStagingRules"/> and <see cref="IStagingReadout"/> (UX return-and-entry §3; M5 flight-dynamics brief
    /// §A), pure and deterministic (simulation time only; state on <see cref="StagingState"/>):
    /// <list type="number">
    /// <item><b>What the next request does</b> (<see cref="StagingNext"/>): ignite, separate, jettison (a shell, or a drop with nothing
    /// to light after it), release, a pair, a lift-off; the stage it drops, whether that stage is firing and what it still holds.</item>
    /// <item><b>Staging pair (in flight):</b> with thrust commanded (the throttle command in effect &gt; 0 — the pilot's, or a program
    /// holding a burn such as EXEC's STAGE) a separation followed by an ignition is one request: the separation now, the ignition at the
    /// next step (the dropped engines' spool-down leaves with them; an engine still lit on what is left does not hold it back).
    /// With the throttle at 0 one request does one thing.</item>
    /// <item><b>Lift-off (the vehicle landed):</b> ignite-then-release, the pad's rule (brief §A finding 2 — separating first would drop
    /// the upper stage onto the lower one while its engine spools, and vehicles do not touch each other): one request lights the next
    /// ignition ahead of its turn with the stage below still attached; once the departing stage's thrust reaches
    /// <see cref="StagingSettings.ReleaseThrustToWeight"/> × its local weight the separation fires by itself (then the ignition's own turn,
    /// a no-op). At throttle 0 the engine waits lit and nothing moves; SPACE then calls the lift-off off (the engine shuts down). A
    /// program's request (a lunar ASCENT) does the same.</item>
    /// <item><b>Lock-out:</b> after any activation pilot requests are consumed and ignored for
    /// <see cref="StagingSettings.LockoutFor"/>(spool time of the engines it lit) — max(1 s, spool + 0.5 s).</item>
    /// <item><b>Confirm to drop a stage with propellant</b> (UX gate B1): a pilot request that would separate a propulsive stage holding
    /// more than <see cref="StagingSettings.FiringPropellantFraction"/> of its propellant — firing or not — only arms; a second within
    /// <see cref="StagingSettings.ConfirmWindow"/> acts (as a pair if the pair rule holds). A spent stage (the Earth ascent's, a pair's)
    /// drops on one request; shells hold no propellant; the lift-off is exempt (the stage stays on the ground).</item>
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
        readonly IDepartingStage _departing;
        readonly StagingSettings _settings;
        readonly StageSummary[] _summaries = new StageSummary[16];

        public StagingRules(UniverseState universe, IStagingService staging, IStageStack stack, IStageActivations activations, IVehicleModuleQuery modules,
            IDepartingStage departing, StagingSettings settings)
        {
            _universe = universe;
            _staging = staging;
            _stack = stack;
            _activations = activations;
            _modules = modules;
            _departing = departing;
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

            if (state.ReleaseActivation >= 0)
            {
                // A lift-off in progress: release the stage below once the departing stage's thrust carries it.
                if (state.ReleaseActivation != vehicle.CurrentStage)
                {
                    state.ReleaseActivation = -1;
                }
                else if (ReleaseReached(vehicle, state.ReleaseActivation))
                {
                    state.ReleaseActivation = -1;
                    Activate(universe, vehicle, time);
                    // The ignition's own turn: its engines are lit already (nothing more fires), the stage list moves on.
                    _staging.ActivateNextStage(universe, vehicle);
                }
            }

            if (state.PairActivation >= 0)
            {
                // The pair's ignition, owed since its separation: the step after it (the dropped engines left with it; an engine still
                // lit on what is left — a sustainer — does not hold it back).
                int owed = state.PairActivation;
                state.PairActivation = -1;
                if (owed == vehicle.CurrentStage)
                {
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
                if (vehicle.CurrentStage < vehicle.Stages.Count && state.ReleaseActivation < 0)
                {
                    commands.LastStageRequestCount++;
                    StagingNext asked = Describe(vehicle, input.Throttle, time);
                    if (asked.Kind == StagingKind.LiftOff ? !LiftOff(universe, vehicle, in asked, time) : !Activate(universe, vehicle, time))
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
            if (next.Kind == StagingKind.None)
            {
                // Nothing a pilot's SPACE may fire (a parachute set is flown on its own key).
                return;
            }

            if (next.ReleasePending && !(input.Throttle > 0))
            {
                // A lift-off waiting for thrust with the throttle closed: SPACE calls it off (the engines lit ahead shut down).
                CancelLiftOff(vehicle);
                return;
            }

            if (next.Locked || state.PairActivation >= 0 || next.ReleasePending)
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
            if (next.Kind == StagingKind.LiftOff)
            {
                LiftOff(universe, vehicle, in next, time);
                return;
            }

            if (Activate(universe, vehicle, time) && next.Kind == StagingKind.Pair && next.IgniteStage > next.Activation)
            {
                state.PairActivation = next.IgniteStage;
            }
        }

        /// <summary>Lights the lift-off's ignition ahead of its turn and waits to release the stage below; false when nothing lit.</summary>
        bool LiftOff(UniverseState universe, VehicleState vehicle, in StagingNext next, double time)
        {
            StageActivation ignition = _activations.Describe(vehicle, next.IgniteStage);
            if (!_staging.IgniteAhead(universe, vehicle, next.IgniteStage))
            {
                return false;
            }

            StagingState state = vehicle.Staging;
            state.ReleaseActivation = next.Activation;
            // Only the departing engines light (A9): the stage below's engines are held shut until it is released.
            _departing.HoldDropped(vehicle, next.Activation);
            state.LockoutUntil = time + _settings.LockoutFor(ignition.IgnitionSpoolTime);
            state.LockoutStage = next.IgniteStage;
            return true;
        }

        /// <summary>Calls off a pending lift-off: the engines lit ahead of their turn shut down; the stack stays landed and whole.</summary>
        void CancelLiftOff(VehicleState vehicle)
        {
            StagingState state = vehicle.Staging;
            int ignite = state.ReleaseActivation + 1;
            _departing.FreeDropped(vehicle, state.ReleaseActivation);
            state.ReleaseActivation = -1;
            if (ignite >= vehicle.Stages.Count)
            {
                return;
            }

            int[] group = vehicle.Stages[ignite];
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (System.Array.IndexOf(group, vehicle.Parts[i].InstanceId) < 0)
                {
                    continue;
                }

                for (int m = 0; m < vehicle.Parts[i].Modules.Count; m++)
                {
                    if (vehicle.Parts[i].Modules[m] is EngineModuleState engine)
                    {
                        engine.Ignited = false;
                    }
                }
            }
        }

        /// <summary>
        /// Does the thrust of the engines that stay on the departing stage (everything <paramref name="release"/> does not drop) reach
        /// the release thrust-to-weight on that stage's weight (<see cref="IDepartingStage"/>, the one home)?
        /// </summary>
        bool ReleaseReached(VehicleState vehicle, int release)
        {
            double thrust = _departing.Thrust(vehicle.Id, release);
            return thrust > 0 && _departing.ThrustToWeight(vehicle.Id, release, thrust) >= _settings.ReleaseThrustToWeight;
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
            double until = time + _settings.LockoutFor(activation.Ignites ? activation.IgnitionSpoolTime : 0.0);
            // The lock-out names the event that sets its end (UX gate S6 should-fix 6): an ignition its stage spooling; a separation none —
            // never an earlier ignition's stage whose spool is long over (RT 04: a shroud jettison read "S4 CORE spooling" minutes after S4 lit).
            bool sets = until >= state.LockoutUntil;
            state.LockoutUntil = System.Math.Max(state.LockoutUntil, until);
            state.LockoutStage = activation.Ignites ? activation.Index : sets ? -1 : state.LockoutStage;
            return true;
        }

        /// <summary>The next request on <paramref name="vehicle"/> with <paramref name="throttle"/> commanded, at <paramref name="time"/>.</summary>
        StagingNext Describe(VehicleState vehicle, double throttle, double time)
        {
            int index = vehicle.CurrentStage;
            StageActivation next = _activations.Describe(vehicle, index);
            if (next.Index < 0 || (next.DeploysParachutes && !next.Ignites && !next.Separates && !next.Releases))
            {
                // Nothing left — or only a parachute set, which is flown on its own key (UX return-and-entry §3: never by staging).
                return StagingNext.None;
            }

            StagingState state = vehicle.Staging;
            double lockout = System.Math.Max(0.0, state.LockoutUntil - time);
            double confirm = state.ConfirmActivation == index && time <= state.ConfirmUntil ? state.ConfirmUntil - time : 0.0;
            double since = time - state.IgnoredAt;

            StagingKind kind;
            int ignite = next.Ignites ? index : -1;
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
                if (lightsNext && (vehicle.Situation == Situation.Landed || state.ReleaseActivation == index))
                {
                    kind = StagingKind.LiftOff;
                    ignite = after.Index;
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

            // Confirm-to-drop (UX gate B1): any request that would drop a propulsive stage still holding more than the fraction asks twice —
            // firing or not, a pair included (a spent stage's pair stays one press); the lift-off leaves its stage on the ground (exempt).
            bool confirmNeeded = next.Separates && next.DroppedStage >= 0 && fraction > _settings.FiringPropellantFraction && kind != StagingKind.LiftOff;
            return new StagingNext(kind, index, ignite, next.DroppedStage, next.DropsRunningEngine, double.IsInfinity(deltaV) ? 0.0 : deltaV, fraction,
                confirmNeeded, confirm, lockout, lockout > 0 ? state.LockoutStage : -1, state.ReleaseActivation == index, next.Releases, since);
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

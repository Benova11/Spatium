using Spatium.Core.Flight;
using Spatium.Gameplay.Hud;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The staging prompt's words (UX return-and-entry §3 rule 1), the one home: what the next SPACE does, read from Core's
    /// <see cref="StagingNext"/> — the verb line, the lock-out countdown, the confirm-to-drop line. Printed after the <c>SPACE</c> key chip.
    /// Rebuilds its string only when what it shows changes (the countdowns in tenths of a second).
    /// </summary>
    public sealed class StagingText
    {
        readonly IUnitFormatter _format;
        readonly FormattedValue _deltaV = new FormattedValue(), _deadBefore = new FormattedValue();
        SeparationVerdict _verdict;
        bool _noPower;
        long _key = long.MinValue;

        public StagingText(IUnitFormatter format)
        {
            _format = format;
        }

        /// <summary>e.g. <c>stage: drop S4 CORE, ignite S7 TLI</c>; empty when nothing is left to stage.</summary>
        public string Text { get; private set; } = string.Empty;

        /// <summary>The prompt reads as a caution: only once a first press has armed a drop (UX gate B1).</summary>
        public bool Caution { get; private set; }

        /// <summary>
        /// The prompt is in the tertiary tone: locked, or a burning stage whose drop needs two presses (the neutral `burning` line — the
        /// destructive option is never the headline, gate B1).
        /// </summary>
        public bool Locked { get; private set; }

        /// <summary>Updates <see cref="Text"/> for <paramref name="next"/>, labels from <paramref name="model"/>; true when it changed.</summary>
        public bool Update(in StagingNext next, IFlightHudModel model) => Update(in next, model, default);

        /// <summary>The prompt reads as a warning: the armed drop leaves a capsule whose battery dies before the interface (UX living-vehicle §6.2).</summary>
        public bool Warning { get; private set; }

        /// <summary>As <see cref="Update(in StagingNext, IFlightHudModel)"/>, the armed jettison worded by the capsule's power verdict (§6.2).</summary>
        public bool Update(in StagingNext next, IFlightHudModel model, SeparationVerdict verdict) => Update(in next, model, verdict, false);

        /// <summary>As above; on a dead bus the prompt says only the pyros act (UX living-vehicle §5.2: they keep their own batteries).</summary>
        public bool Update(in StagingNext next, IFlightHudModel model, SeparationVerdict verdict, bool noPower)
        {
            bool powerChanged = noPower != _noPower;
            _noPower = noPower;
            bool verdictChanged = verdict.Kind != _verdict.Kind || (verdict.Kind == SeparationVerdictKind.DeadBeforeInterface
                                                                    && _format.TimeToShort(verdict.DeadBeforeInterface, _deadBefore));
            _verdict = verdict;
            bool dvChanged = _format.DeltaV(next.DroppedDeltaV, _deltaV);
            long key = (long)next.Kind;
            key = key * 64 + (next.Activation + 1);
            key = key * 64 + (next.IgniteStage + 1);
            key = key * 64 + (next.DroppedStage + 1);
            key = key * 2 + (next.NeedsConfirm ? 1 : 0);
            key = key * 2 + (next.DroppedFiring ? 1 : 0);
            key = key * 2 + (next.ReleasePending ? 1 : 0);
            key = key * 2 + (next.Releases ? 1 : 0);
            key = key * 64 + (next.LockoutStage + 1);
            key = key * 1000 + Tenths(next.LockoutLeft);
            key = key * 1000 + Tenths(next.ConfirmLeft);
            if (key == _key && !dvChanged && !verdictChanged && !powerChanged)
            {
                return false;
            }

            _key = key;
            bool locked = next.Locked && next.Kind != StagingKind.None;
            Warning = next.ConfirmArmed && !locked && verdict.Kind == SeparationVerdictKind.DeadBeforeInterface;
            Caution = next.ConfirmArmed && !locked && !Warning;
            Locked = locked || (next.NeedsConfirm && !next.ConfirmArmed && next.DroppedFiring);
            Text = Build(in next, model);
            return true;
        }

        string Build(in StagingNext next, IFlightHudModel model)
        {
            if (next.Kind == StagingKind.None)
            {
                return string.Empty;
            }

            string dropped = next.DroppedStage >= 0 ? model.StageLabel(next.DroppedStage) : model.StageLabel(next.Activation);
            string ignite = next.IgniteStage >= 0 ? model.StageLabel(next.IgniteStage) : string.Empty;
            if (_noPower && !next.ConfirmArmed)
            {
                return "no power - pyros only";
            }

            if (next.ReleasePending)
            {
                return "lift-off: " + ignite + " lit - releases " + dropped + " as its thrust builds";
            }

            if (next.Locked)
            {
                string seconds = (next.LockoutLeft < 0.05 ? 0.1 : next.LockoutLeft).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                return next.LockoutStage >= 0 ? "locked " + seconds + " s - " + model.StageLabel(next.LockoutStage) + " spooling" : "locked " + seconds + " s";
            }

            if (next.ConfirmArmed)
            {
                // UX living-vehicle §6.2: a capsule left alone says what its battery will do; else the Δv left unused (gate B1).
                switch (_verdict.Kind)
                {
                    case SeparationVerdictKind.DeadBeforeInterface:
                        _format.TimeToShort(_verdict.DeadBeforeInterface, _deadBefore);
                        return "again to drop " + dropped + " - capsule power ends " + _deadBefore.Text + " before EI";
                    case SeparationVerdictKind.ShortOfRecovery:
                        return "again to drop " + dropped + " - capsule power short of 4 h recovery";
                }

                return "again to drop " + dropped + " - " + AlertText.WithUnit(_deltaV) + " unused";
            }

            if (next.NeedsConfirm && next.DroppedFiring)
            {
                // Gate B1: while a stage burns and its drop needs two presses, the prompt only reports it; the drop is worded after press 1.
                return dropped + " burning - " + AlertText.WithUnit(_deltaV) + " left";
            }

            switch (next.Kind)
            {
                case StagingKind.Ignite:
                    return "ignite " + ignite;
                case StagingKind.Release:
                    return next.IgniteStage >= 0 ? "release clamps, ignite " + ignite : "release clamps";
                case StagingKind.Separate:
                    return "separate " + dropped;
                case StagingKind.Jettison:
                    // A jettison that drops a propulsive stage leaves nothing to light after it (UX §3 rule 1's pre-entry row).
                    return next.DroppedStage >= 0 ? "jettison " + dropped + " - capsule continues alone" : "jettison " + dropped;
                case StagingKind.Pair:
                    return "stage: drop " + dropped + ", ignite " + ignite;
                case StagingKind.LiftOff:
                    return "lift-off: ignite " + ignite + ", release " + dropped;
                default:
                    return "activate " + model.StageLabel(next.Activation);
            }
        }

        static long Tenths(double seconds) => seconds > 0 ? System.Math.Min(999L, (long)System.Math.Ceiling(seconds * 10.0)) : 0L;
    }
}

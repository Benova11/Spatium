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
        readonly FormattedValue _deltaV = new FormattedValue();
        long _key = long.MinValue;

        public StagingText(IUnitFormatter format)
        {
            _format = format;
        }

        /// <summary>e.g. <c>stage: drop S4 CORE, ignite S7 TLI</c>; empty when nothing is left to stage.</summary>
        public string Text { get; private set; } = string.Empty;

        /// <summary>The prompt reads as a caution (a confirm armed, or a firing stage to drop).</summary>
        public bool Caution { get; private set; }

        /// <summary>The prompt is locked (shown in the tertiary tone).</summary>
        public bool Locked { get; private set; }

        /// <summary>Updates <see cref="Text"/> for <paramref name="next"/>, labels from <paramref name="model"/>; true when it changed.</summary>
        public bool Update(in StagingNext next, IFlightHudModel model)
        {
            bool dvChanged = _format.DeltaV(next.DroppedDeltaV, _deltaV);
            long key = (long)next.Kind;
            key = key * 64 + (next.Activation + 1);
            key = key * 64 + (next.IgniteStage + 1);
            key = key * 64 + (next.DroppedStage + 1);
            key = key * 2 + (next.NeedsConfirm ? 1 : 0);
            key = key * 2 + (next.ReleasePending ? 1 : 0);
            key = key * 2 + (next.Releases ? 1 : 0);
            key = key * 64 + (next.LockoutStage + 1);
            key = key * 1000 + Tenths(next.LockoutLeft);
            key = key * 1000 + Tenths(next.ConfirmLeft);
            if (key == _key && !dvChanged)
            {
                return false;
            }

            _key = key;
            Locked = next.Locked && next.Kind != StagingKind.None;
            Caution = next.NeedsConfirm && !Locked;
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
                return "again to drop " + dropped + " - firing, " + AlertText.WithUnit(_deltaV) + " left";
            }

            string firing = next.NeedsConfirm ? " (firing - press twice)" : string.Empty;
            switch (next.Kind)
            {
                case StagingKind.Ignite:
                    return "ignite " + ignite;
                case StagingKind.Release:
                    return next.IgniteStage >= 0 ? "release clamps, ignite " + ignite : "release clamps";
                case StagingKind.Separate:
                    return "separate " + dropped + firing;
                case StagingKind.Jettison:
                    return "jettison " + dropped + firing;
                case StagingKind.Pair:
                    return "stage: drop " + dropped + ", ignite " + ignite + firing;
                case StagingKind.LiftOff:
                    return "lift-off: ignite " + ignite + ", release " + dropped;
                default:
                    return "activate " + model.StageLabel(next.Activation);
            }
        }

        static long Tenths(double seconds) => seconds > 0 ? System.Math.Min(999L, (long)System.Math.Ceiling(seconds * 10.0)) : 0L;
    }
}

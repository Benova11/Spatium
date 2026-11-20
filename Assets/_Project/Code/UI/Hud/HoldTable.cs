using Spatium.Core.Flight;
using Spatium.UI.Elements;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The hold row's one table (spec §2.3, §5): each chip's label, the mode it selects and the ball marker that mode
    /// rings. Shared by the flight HUD and the map's flight strip.
    /// </summary>
    static class HoldTable
    {
        public static readonly string[] Labels = { "OFF", "STAB", "PRO", "RETRO", "NRM", "ANRM", "RAD+", "RAD−" };

        public static readonly AttitudeMode[] Modes =
        {
            AttitudeMode.Free, AttitudeMode.StabilityAssist, AttitudeMode.Prograde, AttitudeMode.Retrograde,
            AttitudeMode.Normal, AttitudeMode.AntiNormal, AttitudeMode.RadialOut, AttitudeMode.RadialIn,
        };

        static readonly BallMarker[] Markers =
        {
            BallMarker.None, BallMarker.None, BallMarker.Prograde, BallMarker.Retrograde, BallMarker.Normal,
            BallMarker.AntiNormal, BallMarker.RadialOut, BallMarker.RadialIn,
        };

        /// <summary>The ball marker a mode holds; <see cref="BallMarker.None"/> for modes without one.</summary>
        public static BallMarker MarkerOf(AttitudeMode mode)
        {
            int i = IndexOf(mode);
            return i >= 0 ? Markers[i] : BallMarker.None;
        }

        /// <summary>The chip label for a mode (<c>MNV</c>, <c>DIR</c> for modes without a chip yet).</summary>
        public static string LabelOf(AttitudeMode mode)
        {
            int i = IndexOf(mode);
            return i >= 0 ? Labels[i] : mode == AttitudeMode.Manoeuvre ? "MNV" : "DIR";
        }

        /// <summary>The chip index of a mode; −1 for modes without a chip.</summary>
        public static int IndexOf(AttitudeMode mode)
        {
            for (int i = 0; i < Modes.Length; i++)
            {
                if (Modes[i] == mode)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}

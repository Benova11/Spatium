using Spatium.Core.Flight;
using Spatium.UI.Elements;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The hold row's one table (spec §2.3, §5; planning UX §4.2 adds MNV): each chip's label, the mode it selects and the
    /// ball marker that mode rings. Shared by the flight HUD and the map's flight strip.
    /// </summary>
    static class HoldTable
    {
        public static readonly string[] Labels = { "OFF", "STAB", "PRO", "RETRO", "NRM", "ANRM", "RAD+", "RAD−", "MNV", "ENTRY", "SUN" };

        /// <summary>The MNV chip's index: shown only once a node exists (planning UX §6.3).</summary>
        public const int ManoeuvreChip = 8;

        /// <summary>The ENTRY chip's index (UX return-and-entry §9.3): shown only with a heat shield aboard and an entry ahead (the entry column).</summary>
        public const int EntryChip = 9;

        /// <summary>The SUN chip's index (UX living-vehicle §4): the wings square to the Sun; shown with wings aboard.</summary>
        public const int SunChip = 10;

        public static readonly AttitudeMode[] Modes =
        {
            AttitudeMode.Free, AttitudeMode.StabilityAssist, AttitudeMode.Prograde, AttitudeMode.Retrograde,
            AttitudeMode.Normal, AttitudeMode.AntiNormal, AttitudeMode.RadialOut, AttitudeMode.RadialIn, AttitudeMode.Manoeuvre,
            AttitudeMode.Entry, AttitudeMode.Sun,
        };

        static readonly BallMarker[] Markers =
        {
            BallMarker.None, BallMarker.None, BallMarker.Prograde, BallMarker.Retrograde, BallMarker.Normal,
            BallMarker.AntiNormal, BallMarker.RadialOut, BallMarker.RadialIn, BallMarker.Manoeuvre,
            BallMarker.None, BallMarker.None,
        };

        /// <summary>The ball marker a mode holds; <see cref="BallMarker.None"/> for modes without one.</summary>
        public static BallMarker MarkerOf(AttitudeMode mode)
        {
            int i = IndexOf(mode);
            return i >= 0 ? Markers[i] : BallMarker.None;
        }

        /// <summary>The chip label for a mode (<c>DIR</c> for modes without a chip yet).</summary>
        public static string LabelOf(AttitudeMode mode)
        {
            int i = IndexOf(mode);
            return i >= 0 ? Labels[i] : "DIR";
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

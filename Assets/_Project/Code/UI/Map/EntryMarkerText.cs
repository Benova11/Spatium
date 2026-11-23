using Spatium.Core.Math;
using Spatium.Core.Terrain;
using Spatium.Gameplay.Map;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;

namespace Spatium.UI.Map
{
    /// <summary>
    /// The return's map words (UX return-and-entry §7.3): <c>EI −6.38 deg</c> / <c>in 3d 02h</c> and <c>Splash 27.3 N 141.2 W ocean</c> /
    /// <c>in 3d 02h 52m</c>. Strings rebuilt only when a quoted value changes.
    /// </summary>
    sealed class EntryMarkerText
    {
        readonly IUnitFormatter _format;
        readonly FormattedValue _gamma = new FormattedValue();
        long _key = long.MinValue;

        public EntryMarkerText(IUnitFormatter format)
        {
            _format = format;
        }

        public string Label { get; private set; } = string.Empty;

        public string Sub { get; private set; } = string.Empty;

        /// <summary>Re-words <paramref name="marker"/>; <paramref name="time"/> is the slot's time read-out. True when the words changed.</summary>
        public bool Update(in MapMarker marker, FormattedValue time)
        {
            bool changed = _format.TimeTo(marker.TimeTo, time);
            if (marker.Kind == MapMarkerKind.EntryInterface)
            {
                changed |= _format.FlightPathAngle(marker.Value, _gamma);
                if (changed)
                {
                    Label = "EI " + AlertText.WithUnit(_gamma);
                    Sub = "in " + time.Text;
                }

                return changed;
            }

            // The position at display precision (0.01 deg): rebuilt only when it or the time changed.
            long key = (long)System.Math.Round(marker.Value * MathD.RadiansToDegrees * 100) * 100000 + (long)System.Math.Round(marker.Value2 * MathD.RadiansToDegrees * 100) * 10 + marker.Id;
            if (!changed && key == _key)
            {
                return false;
            }

            _key = key;
            string kind = (SurfaceKind)marker.Id == SurfaceKind.Water ? "ocean" : "land";
            Label = "Splash " + EntryText.Position(marker.Value * MathD.RadiansToDegrees, marker.Value2 * MathD.RadiansToDegrees) + " " + kind;
            Sub = "in " + time.Text;
            return true;
        }
    }
}

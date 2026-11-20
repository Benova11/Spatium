using UnityEngine;

namespace Spatium.Gameplay.Map
{
    /// <summary>What a map marker marks.</summary>
    public enum MapMarkerKind
    {
        Vehicle,
        Body,
        Apoapsis,
        Periapsis,
        ReferenceChange,
        Impact,
    }

    /// <summary>A labelled point on the map, already projected to the screen (pixels, origin bottom-left).</summary>
    public readonly struct MapMarker
    {
        public MapMarker(MapMarkerKind kind, Vector2 screenPosition, bool onScreen, string label, double altitude, double timeTo)
        {
            Kind = kind;
            ScreenPosition = screenPosition;
            OnScreen = onScreen;
            Label = label;
            Altitude = altitude;
            TimeTo = timeTo;
        }

        public MapMarkerKind Kind { get; }
        public Vector2 ScreenPosition { get; }
        public bool OnScreen { get; }

        /// <summary>The body or vehicle name; empty for apsides.</summary>
        public string Label { get; }

        /// <summary>Altitude above the reference body's radius, metres (apsides, impact); NaN otherwise.</summary>
        public double Altitude { get; }

        /// <summary>Seconds until the vehicle reaches the point; NaN when not applicable.</summary>
        public double TimeTo { get; }
    }
}

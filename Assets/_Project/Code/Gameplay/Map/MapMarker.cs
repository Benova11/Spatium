using UnityEngine;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// A labelled point on the map, already projected to the screen (pixels, origin bottom-left), with the values its label
    /// quotes (SI; the overlay formats them). An immutable value.
    /// </summary>
    public readonly struct MapMarker
    {
        public MapMarker(MapMarkerKind kind, Vector2 screenPosition, bool onScreen, string label, double altitude, double timeTo)
            : this(kind, screenPosition, onScreen, label, altitude, timeTo, string.Empty, false, 0, double.NaN, false)
        {
        }

        public MapMarker(MapMarkerKind kind, Vector2 screenPosition, bool onScreen, string label, double altitude, double timeTo,
            string bodyName, bool planned, int id, double value, bool emphasised, int state = 0, double value2 = double.NaN)
        {
            Value2 = value2;
            State = state;
            Kind = kind;
            ScreenPosition = screenPosition;
            OnScreen = onScreen;
            Label = label;
            Altitude = altitude;
            TimeTo = timeTo;
            BodyName = bodyName ?? string.Empty;
            Planned = planned;
            Id = id;
            Value = value;
            Emphasised = emphasised;
        }

        public MapMarkerKind Kind { get; }
        public Vector2 ScreenPosition { get; }
        public bool OnScreen { get; }

        /// <summary>The body or vehicle name; empty for path markers.</summary>
        public string Label { get; }

        /// <summary>Altitude above the reference body's radius, metres (apsides, impact); NaN otherwise.</summary>
        public double Altitude { get; }

        /// <summary>Seconds until the vehicle reaches the point; NaN when not applicable.</summary>
        public double TimeTo { get; }

        /// <summary>The body a path marker is about — <c>Pe 112.4 km (Moon)</c>, <c>SOI Moon</c>; empty when none.</summary>
        public string BodyName { get; }

        /// <summary>On a planned path (drawn in <c>text.primary</c>).</summary>
        public bool Planned { get; }

        /// <summary>The node's id (nodes), the node number for its label (<see cref="Value"/>), or the body's index (bodies).</summary>
        public int Id { get; }

        /// <summary>
        /// A kind's extra value: the node number (nodes), the CA distance (m), the ring radius (m), 1 for an SOI exit and 0 for an
        /// entry (reference changes), NaN when unused.
        /// </summary>
        public double Value { get; }

        /// <summary>
        /// Raised in the label priority (UX §8 clutter): the selected node, the next node, a reference change into the target,
        /// the periapsis at the target.
        /// </summary>
        public bool Emphasised { get; }

        /// <summary>A node's state (<see cref="Spatium.Core.Planning.ManoeuvreNodeState"/> as an int: styling PLANNED / NEXT / IMMINENT / MISSED / INVALID).</summary>
        public int State { get; }

        /// <summary>A kind's second value (the splash marker's longitude, rad); NaN when unused.</summary>
        public double Value2 { get; }
    }
}

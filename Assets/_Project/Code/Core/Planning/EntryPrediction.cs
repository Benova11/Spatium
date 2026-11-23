using Spatium.Core.Bodies;
using Spatium.Core.Orbits;
using Spatium.Core.Terrain;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The entry a predicted path makes (caller-owned, filled by <see cref="IEntryPredictor"/>; UX §17 <c>entry_pred.*</c>): where
    /// and when it crosses its body's entry interface, its speed and flight-path angle there (inertial — the corridor's frame —
    /// and air-relative), the corridor fit, the vacuum periapsis, a ballistic peak-g bound, and the predicted landing point on the
    /// rotating body with its surface kind and the footprint's ends. SI; angles in rad; positions in the body-fixed frame.
    /// </summary>
    public sealed class EntryPrediction
    {
        /// <summary>True when the path crosses an entry interface inbound.</summary>
        public bool HasEntry { get; set; }

        public BodyId Body { get; set; }

        /// <summary>The patch on which the interface is crossed.</summary>
        public int PatchIndex { get; set; } = -1;

        /// <summary>When the interface is crossed, s.</summary>
        public double InterfaceTime { get; set; } = double.NaN;

        /// <summary>The state at the interface, BCI.</summary>
        public StateVector InterfaceState { get; set; }

        /// <summary>The interface's altitude above the reference radius, m.</summary>
        public double InterfaceAltitude { get; set; } = double.NaN;

        /// <summary>Inertial speed at the interface, m/s.</summary>
        public double Speed { get; set; } = double.NaN;

        /// <summary>Inertial flight-path angle at the interface, rad (negative inbound): the corridor's γ_EI.</summary>
        public double FlightPathAngle { get; set; } = double.NaN;

        /// <summary>Speed relative to the co-rotating air at the interface, m/s.</summary>
        public double RelativeSpeed { get; set; } = double.NaN;

        /// <summary>Air-relative flight-path angle at the interface, rad.</summary>
        public double RelativeFlightPathAngle { get; set; } = double.NaN;

        /// <summary>True when the interface speed exceeds the local circular speed (the skip-out limit applies).</summary>
        public bool SuperCircular { get; set; }

        public EntryCorridorFit Fit { get; set; }

        /// <summary>The conic's periapsis altitude in vacuum, m.</summary>
        public double PeriapsisAltitude { get; set; } = double.NaN;

        /// <summary>The interface point on the body (body-fixed).</summary>
        public GeodeticCoordinate InterfacePoint { get; set; }

        /// <summary>The air-relative heading at the interface, rad from north toward east.</summary>
        public double Heading { get; set; } = double.NaN;

        /// <summary>True when the body has reference ranges, so a landing point is predicted.</summary>
        public bool HasLandingPoint { get; set; }

        /// <summary>The predicted landing point at the nominal range along the ground track (body-fixed, altitude 0).</summary>
        public GeodeticCoordinate LandingPoint { get; set; }

        /// <summary>The surface at <see cref="LandingPoint"/>.</summary>
        public SurfaceKind LandingKind { get; set; }

        /// <summary>The predicted landing time, s.</summary>
        public double LandingTime { get; set; } = double.NaN;

        /// <summary>The footprint's near end (full lift-down), body-fixed.</summary>
        public GeodeticCoordinate FootprintShort { get; set; }

        /// <summary>The footprint's far end (full lift-up), body-fixed.</summary>
        public GeodeticCoordinate FootprintLong { get; set; }

        /// <summary>Copies every field of <paramref name="from"/> (a reader keeping an entry across predictions; S5 T5).</summary>
        public void CopyFrom(EntryPrediction from)
        {
            HasEntry = from.HasEntry;
            Body = from.Body;
            PatchIndex = from.PatchIndex;
            InterfaceTime = from.InterfaceTime;
            InterfaceState = from.InterfaceState;
            InterfaceAltitude = from.InterfaceAltitude;
            Speed = from.Speed;
            FlightPathAngle = from.FlightPathAngle;
            RelativeSpeed = from.RelativeSpeed;
            RelativeFlightPathAngle = from.RelativeFlightPathAngle;
            SuperCircular = from.SuperCircular;
            Fit = from.Fit;
            PeriapsisAltitude = from.PeriapsisAltitude;
            InterfacePoint = from.InterfacePoint;
            Heading = from.Heading;
            HasLandingPoint = from.HasLandingPoint;
            LandingPoint = from.LandingPoint;
            LandingKind = from.LandingKind;
            LandingTime = from.LandingTime;
            FootprintShort = from.FootprintShort;
            FootprintLong = from.FootprintLong;
        }

        /// <summary>Resets to "no entry".</summary>
        public void Clear()
        {
            HasEntry = false;
            Body = BodyId.None;
            PatchIndex = -1;
            InterfaceTime = double.NaN;
            InterfaceState = default;
            InterfaceAltitude = double.NaN;
            Speed = double.NaN;
            FlightPathAngle = double.NaN;
            RelativeSpeed = double.NaN;
            RelativeFlightPathAngle = double.NaN;
            SuperCircular = false;
            Fit = EntryCorridorFit.None;
            PeriapsisAltitude = double.NaN;
            InterfacePoint = default;
            Heading = double.NaN;
            HasLandingPoint = false;
            LandingPoint = default;
            LandingKind = SurfaceKind.Land;
            LandingTime = double.NaN;
            FootprintShort = default;
            FootprintLong = default;
        }
    }
}

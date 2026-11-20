namespace Spatium.Core.Vehicles
{
    /// <summary>A vehicle's osculating orbit about its reference body (SI; altitudes above the reference radius).</summary>
    public readonly struct OrbitShape
    {
        public OrbitShape(
            double semiMajorAxis,
            double eccentricity,
            double inclination,
            double apoapsisAltitude,
            double periapsisAltitude,
            double timeToApoapsis,
            double timeToPeriapsis,
            double period)
        {
            SemiMajorAxis = semiMajorAxis;
            Eccentricity = eccentricity;
            Inclination = inclination;
            ApoapsisAltitude = apoapsisAltitude;
            PeriapsisAltitude = periapsisAltitude;
            TimeToApoapsis = timeToApoapsis;
            TimeToPeriapsis = timeToPeriapsis;
            Period = period;
        }

        /// <summary>a, m (negative for a hyperbola).</summary>
        public double SemiMajorAxis { get; }

        public double Eccentricity { get; }

        /// <summary>Angle between the orbit normal and the body's north pole, rad, 0..π (to the body's equator).</summary>
        public double Inclination { get; }

        /// <summary>Apoapsis altitude, m; +∞ on an open orbit.</summary>
        public double ApoapsisAltitude { get; }

        /// <summary>Periapsis altitude, m.</summary>
        public double PeriapsisAltitude { get; }

        /// <summary>s; +∞ on an open or circular orbit.</summary>
        public double TimeToApoapsis { get; }

        /// <summary>s; +∞ on a circular orbit or an open one already past periapsis.</summary>
        public double TimeToPeriapsis { get; }

        /// <summary>s; +∞ on an open orbit.</summary>
        public double Period { get; }

        /// <summary>True for a bound (elliptic) orbit.</summary>
        public bool IsClosed => Eccentricity < 1.0 && SemiMajorAxis > 0;
    }
}

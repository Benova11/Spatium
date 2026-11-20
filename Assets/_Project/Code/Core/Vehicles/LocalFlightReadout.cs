namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A vehicle's motion and attitude relative to the local surface frame below it (east, north, up). Angles in rad:
    /// heading 0..2π clockwise from north (π/2 = east) of the nose; pitch −π/2..π/2 of the nose above the horizon; roll
    /// −π..π, positive rolled right (crew-up +Y turned toward the vehicle's right, −X), measured from the vertical plane through the nose
    /// (from north when the nose points straight up or down).
    /// </summary>
    public readonly struct LocalFlightReadout
    {
        public LocalFlightReadout(
            double altitude,
            double orbitalSpeed,
            double surfaceSpeed,
            double verticalSpeed,
            double heading,
            double pitch,
            double roll)
        {
            Altitude = altitude;
            OrbitalSpeed = orbitalSpeed;
            SurfaceSpeed = surfaceSpeed;
            VerticalSpeed = verticalSpeed;
            Heading = heading;
            Pitch = pitch;
            Roll = roll;
        }

        /// <summary>Centre-of-mass altitude above the reference radius, m.</summary>
        public double Altitude { get; }

        /// <summary>Speed in the body-centred inertial frame, m/s.</summary>
        public double OrbitalSpeed { get; }

        /// <summary>Speed relative to the rotating surface (|v − ω×r|), m/s.</summary>
        public double SurfaceSpeed { get; }

        /// <summary>Rate of change of the distance from the body's centre, m/s (positive up).</summary>
        public double VerticalSpeed { get; }

        public double Heading { get; }
        public double Pitch { get; }
        public double Roll { get; }
    }
}

using Spatium.Core.Aerodynamics;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A vehicle's motion and attitude relative to the local surface frame below it (east, north, up). Angles in rad:
    /// heading 0..2π clockwise from north (π/2 = east) of the nose; pitch −π/2..π/2 of the nose above the horizon; roll
    /// −π..π, positive rolled right (crew-up +Y turned toward the vehicle's right, −X), measured from the vertical plane through the nose
    /// (from north when the nose points straight up or down). <see cref="Air"/> carries the air data (air-relative speed,
    /// Mach, dynamic pressure, angle of attack, static pressure, density) and <see cref="MaxDynamicPressure"/> the max-Q so far.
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
            double roll,
            FlightConditions air,
            DynamicPressurePeak maxDynamicPressure)
        {
            Air = air;
            MaxDynamicPressure = maxDynamicPressure;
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

        /// <summary>The air the vehicle flies through: <see cref="FlightConditions.AirSpeed"/>, <see cref="FlightConditions.Mach"/>,
        /// <see cref="FlightConditions.DynamicPressure"/> (Pa), <see cref="FlightConditions.AngleOfAttack"/> (rad), and the
        /// static pressure and density in <see cref="FlightConditions.Air"/>. Zero in vacuum.</summary>
        public FlightConditions Air { get; }

        /// <summary>Max-Q so far (peak dynamic pressure, its time and altitude).</summary>
        public DynamicPressurePeak MaxDynamicPressure { get; }
    }
}

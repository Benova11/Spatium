using Spatium.Core.Atmosphere;
using Spatium.Core.Math;

namespace Spatium.Core.Aerodynamics
{
    /// <summary>
    /// The air a vehicle flies through at one instant (SI): the ambient air at its altitude and its motion relative to
    /// that air, which co-rotates with the body (v_air = v − ω × r). In vacuum everything but the air speed is 0.
    /// </summary>
    public readonly struct FlightConditions
    {
        public FlightConditions(double altitude, AtmosphereSample air, Vector3d airVelocity, double airSpeed, double mach, double dynamicPressure, double angleOfAttack)
        {
            Altitude = altitude;
            Air = air;
            AirVelocity = airVelocity;
            AirSpeed = airSpeed;
            Mach = mach;
            DynamicPressure = dynamicPressure;
            AngleOfAttack = angleOfAttack;
        }

        /// <summary>Altitude of the centre of mass above the body's reference radius, m.</summary>
        public double Altitude { get; }

        /// <summary>The ambient air (density, static pressure, temperature, speed of sound).</summary>
        public AtmosphereSample Air { get; }

        /// <summary>Velocity relative to the co-rotating air, m/s, BCI.</summary>
        public Vector3d AirVelocity { get; }

        /// <summary>|<see cref="AirVelocity"/>|, m/s.</summary>
        public double AirSpeed { get; }

        /// <summary>Air speed / speed of sound; 0 in vacuum.</summary>
        public double Mach { get; }

        /// <summary>q = ½ρ·|v_air|², Pa.</summary>
        public double DynamicPressure { get; }

        /// <summary>Total angle of attack: the angle between the nose (+Z) and the air-relative velocity, 0..π rad; 0 when not moving through the air.</summary>
        public double AngleOfAttack { get; }
    }
}

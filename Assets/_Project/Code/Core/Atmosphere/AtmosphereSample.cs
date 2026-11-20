namespace Spatium.Core.Atmosphere
{
    /// <summary>The state of the air at one place (SI). <see cref="Vacuum"/> (all zero) above an atmosphere and on airless bodies.</summary>
    public readonly struct AtmosphereSample
    {
        public AtmosphereSample(double density, double pressure, double temperature, double speedOfSound)
        {
            Density = density;
            Pressure = pressure;
            Temperature = temperature;
            SpeedOfSound = speedOfSound;
        }

        /// <summary>No air: every field 0.</summary>
        public static AtmosphereSample Vacuum => default;

        /// <summary>Density, kg/m³.</summary>
        public double Density { get; }

        /// <summary>Static pressure, Pa.</summary>
        public double Pressure { get; }

        /// <summary>Temperature, K (0 in vacuum).</summary>
        public double Temperature { get; }

        /// <summary>Speed of sound, m/s (0 in vacuum).</summary>
        public double SpeedOfSound { get; }

        /// <summary>True where there is air.</summary>
        public bool HasAir => Density > 0;
    }
}

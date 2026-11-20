namespace Spatium.Core.Bodies
{
    /// <summary>
    /// One node of the upper-atmosphere tail above the layered model (immutable): tabulated state at a geometric altitude.
    /// Between nodes density and pressure fall exponentially (log-linear interpolation, a per-segment scale height) and
    /// temperature varies linearly.
    /// </summary>
    public readonly struct AtmosphereTailNode
    {
        /// <param name="altitude">Geometric altitude above the reference radius, m.</param>
        /// <param name="temperature">Kinetic temperature, K.</param>
        /// <param name="pressure">Pressure, Pa (&gt; 0).</param>
        /// <param name="density">Density, kg/m³ (&gt; 0).</param>
        public AtmosphereTailNode(double altitude, double temperature, double pressure, double density)
        {
            Altitude = altitude;
            Temperature = temperature;
            Pressure = pressure;
            Density = density;
        }

        /// <summary>Geometric altitude, m.</summary>
        public double Altitude { get; }

        /// <summary>Kinetic temperature, K.</summary>
        public double Temperature { get; }

        /// <summary>Pressure, Pa.</summary>
        public double Pressure { get; }

        /// <summary>Density, kg/m³.</summary>
        public double Density { get; }
    }
}

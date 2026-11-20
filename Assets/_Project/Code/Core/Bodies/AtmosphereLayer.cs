namespace Spatium.Core.Bodies
{
    /// <summary>
    /// One layer of a layered standard atmosphere (immutable): from its base geopotential altitude the temperature changes
    /// linearly with geopotential altitude at <see cref="LapseRate"/> up to the next layer's base. Base pressures are not
    /// data: they follow from the sea-level pressure by the hydrostatic equation (the model chains them).
    /// </summary>
    public readonly struct AtmosphereLayer
    {
        /// <param name="baseGeopotentialAltitude">Geopotential altitude of the layer's base, m′.</param>
        /// <param name="baseTemperature">Temperature at the base, K.</param>
        /// <param name="lapseRate">dT/dH, K per geopotential metre (negative = cooling with height, 0 = isothermal).</param>
        public AtmosphereLayer(double baseGeopotentialAltitude, double baseTemperature, double lapseRate)
        {
            BaseGeopotentialAltitude = baseGeopotentialAltitude;
            BaseTemperature = baseTemperature;
            LapseRate = lapseRate;
        }

        /// <summary>Geopotential altitude of the base, m′.</summary>
        public double BaseGeopotentialAltitude { get; }

        /// <summary>Temperature at the base, K.</summary>
        public double BaseTemperature { get; }

        /// <summary>dT/dH, K/m′.</summary>
        public double LapseRate { get; }
    }
}

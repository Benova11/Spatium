using System;
using Spatium.Core.Bodies;

namespace Spatium.Core.Atmosphere
{
    /// <summary>
    /// The formulas of a layered standard atmosphere (the one home for them), evaluated over one
    /// <see cref="AtmosphereDefinition"/>. Built once per body: the layer base pressures are chained hydrostatically from
    /// the sea-level pressure and the tail is joined to the layered model's value at its top. Allocation-free per sample.
    /// <list type="bullet">
    /// <item>Geopotential altitude H = r₀·z/(r₀ + z).</item>
    /// <item>In a layer with base H_b, T_b, p_b and lapse rate L: T = T_b + L·(H − H_b);
    /// p = p_b·(T/T_b)^(−g₀/(R·L)) for L ≠ 0, p = p_b·exp(−g₀·(H − H_b)/(R·T_b)) for L = 0; ρ = p/(R·T).</item>
    /// <item>Tail (geometric z between nodes i, i+1, the first node being the layered model at its top):
    /// ρ = ρ_i·(ρ_{i+1}/ρ_i)^f, p likewise, T = T_i + (T_{i+1} − T_i)·f, f = (z − z_i)/(z_{i+1} − z_i). Past the last
    /// node (below the height) the last segment's scale heights continue, T held.</item>
    /// <item>Speed of sound a = √(γ·R·T). Vacuum at and above the height.</item>
    /// </list>
    /// </summary>
    public sealed class AtmosphereProfile
    {
        readonly AtmosphereDefinition _definition;
        readonly double[] _basePressure;
        readonly double[] _tailAltitude;
        readonly double[] _tailTemperature;
        readonly double[] _tailLogPressure;
        readonly double[] _tailLogDensity;

        public AtmosphereProfile(AtmosphereDefinition definition)
        {
            _definition = definition ?? throw new ArgumentNullException(nameof(definition));
            if (!definition.HasAtmosphere)
            {
                _basePressure = Array.Empty<double>();
                _tailAltitude = _tailTemperature = _tailLogPressure = _tailLogDensity = Array.Empty<double>();
                return;
            }

            int layers = definition.Layers.Count;
            _basePressure = new double[layers];
            _basePressure[0] = definition.SeaLevelPressure;
            for (int i = 1; i < layers; i++)
            {
                AtmosphereLayer below = definition.Layers[i - 1];
                _basePressure[i] = LayerPressure(below, _basePressure[i - 1], definition.Layers[i].BaseGeopotentialAltitude);
            }

            // Node 0 of the tail is the layered model at its top, so the profile is continuous there.
            int nodes = definition.Tail.Count + 1;
            _tailAltitude = new double[nodes];
            _tailTemperature = new double[nodes];
            _tailLogPressure = new double[nodes];
            _tailLogDensity = new double[nodes];
            Layered(definition.LayeredTop, out double t0, out double p0);
            Set(0, definition.LayeredTop, t0, p0, p0 / (definition.GasConstant * t0));
            for (int i = 1; i < nodes; i++)
            {
                AtmosphereTailNode node = definition.Tail[i - 1];
                Set(i, node.Altitude, node.Temperature, node.Pressure, node.Density);
            }
        }

        /// <summary>The air at geometric <paramref name="altitude"/>, m.</summary>
        public AtmosphereSample At(double altitude)
        {
            AtmosphereDefinition d = _definition;
            if (!d.HasAtmosphere || !(altitude < d.Height))
            {
                return AtmosphereSample.Vacuum;
            }

            double temperature, pressure, density;
            if (altitude <= d.LayeredTop)
            {
                Layered(altitude, out temperature, out pressure);
                density = pressure / (d.GasConstant * temperature);
            }
            else
            {
                Tail(altitude, out temperature, out pressure, out density);
            }

            return new AtmosphereSample(density, pressure, temperature, System.Math.Sqrt(d.HeatCapacityRatio * d.GasConstant * temperature));
        }

        void Layered(double altitude, out double temperature, out double pressure)
        {
            AtmosphereDefinition d = _definition;
            double r0 = d.GeopotentialRadius;
            double h = r0 * altitude / (r0 + altitude);
            int i = d.Layers.Count - 1;
            while (i > 0 && h < d.Layers[i].BaseGeopotentialAltitude)
            {
                i--;
            }

            AtmosphereLayer layer = d.Layers[i];
            temperature = layer.BaseTemperature + layer.LapseRate * (h - layer.BaseGeopotentialAltitude);
            pressure = LayerPressure(layer, _basePressure[i], h);
        }

        double LayerPressure(AtmosphereLayer layer, double basePressure, double geopotentialAltitude)
        {
            double g0OverR = _definition.ReferenceGravity / _definition.GasConstant;
            double dh = geopotentialAltitude - layer.BaseGeopotentialAltitude;
            if (layer.LapseRate == 0)
            {
                return basePressure * System.Math.Exp(-g0OverR * dh / layer.BaseTemperature);
            }

            double ratio = (layer.BaseTemperature + layer.LapseRate * dh) / layer.BaseTemperature;
            return basePressure * System.Math.Pow(ratio, -g0OverR / layer.LapseRate);
        }

        void Tail(double altitude, out double temperature, out double pressure, out double density)
        {
            int last = _tailAltitude.Length - 1;
            if (last == 0)
            {
                // No nodes: hold the top's temperature and its pressure scale height (isothermal continuation).
                double t = _tailTemperature[0];
                double scale = _definition.GasConstant * t / _definition.ReferenceGravity;
                double fall = -(altitude - _tailAltitude[0]) / scale;
                temperature = t;
                pressure = System.Math.Exp(_tailLogPressure[0] + fall);
                density = System.Math.Exp(_tailLogDensity[0] + fall);
                return;
            }

            int i = 0;
            while (i < last - 1 && altitude > _tailAltitude[i + 1])
            {
                i++;
            }

            double f = (altitude - _tailAltitude[i]) / (_tailAltitude[i + 1] - _tailAltitude[i]);
            temperature = f <= 1
                ? _tailTemperature[i] + (_tailTemperature[i + 1] - _tailTemperature[i]) * f
                : _tailTemperature[i + 1];
            pressure = System.Math.Exp(_tailLogPressure[i] + (_tailLogPressure[i + 1] - _tailLogPressure[i]) * f);
            density = System.Math.Exp(_tailLogDensity[i] + (_tailLogDensity[i + 1] - _tailLogDensity[i]) * f);
        }

        void Set(int i, double altitude, double temperature, double pressure, double density)
        {
            _tailAltitude[i] = altitude;
            _tailTemperature[i] = temperature;
            _tailLogPressure[i] = System.Math.Log(pressure);
            _tailLogDensity[i] = System.Math.Log(density);
        }
    }
}

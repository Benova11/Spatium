using System;
using System.Collections.Generic;

namespace Spatium.Core.Bodies
{
    /// <summary>
    /// A body's atmosphere (immutable data; the formulas are <c>Atmosphere.AtmosphereProfile</c>'s). Airless bodies use
    /// the Null Object <see cref="None"/>, never <c>null</c>.
    /// <para>The profile is a layered standard atmosphere (the US Standard Atmosphere 1976 form): up to
    /// <see cref="LayeredTop"/> (geometric) the temperature is piecewise linear in geopotential altitude
    /// H = r₀·z/(r₀ + z) (<see cref="GeopotentialRadius"/>), pressure follows hydrostatically from
    /// <see cref="SeaLevelPressure"/> with <see cref="ReferenceGravity"/>, density from the ideal-gas law with
    /// <see cref="GasConstant"/>. Above it, <see cref="Tail"/> nodes (geometric altitude) continue the profile
    /// exponentially up to <see cref="Height"/>, above which there is vacuum. Speed of sound √(γ·R·T) with
    /// <see cref="HeatCapacityRatio"/>.</para>
    /// </summary>
    public sealed class AtmosphereDefinition
    {
        /// <summary>No atmosphere.</summary>
        public static readonly AtmosphereDefinition None = new AtmosphereDefinition();

        AtmosphereDefinition()
        {
            HasAtmosphere = false;
            Layers = Array.Empty<AtmosphereLayer>();
            Tail = Array.Empty<AtmosphereTailNode>();
            Entry = EntryCorridor.None;
        }

        /// <param name="height">Top of the atmosphere above the reference radius, m (&gt; 0): vacuum above.</param>
        /// <param name="seaLevelPressure">Pressure at altitude 0, Pa.</param>
        /// <param name="gasConstant">Specific gas constant R = R*/M₀, J/(kg·K).</param>
        /// <param name="heatCapacityRatio">γ (speed of sound).</param>
        /// <param name="referenceGravity">The g₀ of the hydrostatic equation and the geopotential, m/s².</param>
        /// <param name="geopotentialRadius">r₀ of the geopotential altitude, m.</param>
        /// <param name="layers">The layers, first at geopotential 0, bases ascending.</param>
        /// <param name="layeredTop">Geometric altitude where the layered model hands over to the tail, m.</param>
        /// <param name="tail">Tail nodes above <paramref name="layeredTop"/>, ascending; may be empty when the layers reach <paramref name="height"/>.</param>
        /// <param name="entry">The entry interface and corridor; <see cref="EntryCorridor.None"/> when omitted.</param>
        /// <param name="stagnationHeatingConstant">
        /// The Sutton–Graves constant k of this air, kg^½/m (q̇ = k·√(ρ/R_n)·V³); 0 when omitted: no convective heating is computed.
        /// </param>
        public AtmosphereDefinition(
            double height,
            double seaLevelPressure,
            double gasConstant,
            double heatCapacityRatio,
            double referenceGravity,
            double geopotentialRadius,
            IReadOnlyList<AtmosphereLayer> layers,
            double layeredTop,
            IReadOnlyList<AtmosphereTailNode> tail,
            EntryCorridor entry = null,
            double stagnationHeatingConstant = 0)
        {
            if (!(stagnationHeatingConstant >= 0))
            {
                throw new ArgumentOutOfRangeException(nameof(stagnationHeatingConstant));
            }

            StagnationHeatingConstant = stagnationHeatingConstant;
            if (!(height > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(height), height, "An atmosphere needs a positive height; use AtmosphereDefinition.None for none.");
            }

            if (!(seaLevelPressure > 0) || !(gasConstant > 0) || !(heatCapacityRatio > 1) || !(referenceGravity > 0) || !(geopotentialRadius > 0))
            {
                throw new ArgumentException("An atmosphere needs positive sea-level pressure, gas constant, g₀, r₀ and γ > 1.");
            }

            if (layers == null || layers.Count == 0 || layers[0].BaseGeopotentialAltitude != 0)
            {
                throw new ArgumentException("An atmosphere needs at least one layer, the first based at 0.", nameof(layers));
            }

            for (int i = 0; i < layers.Count; i++)
            {
                if (!(layers[i].BaseTemperature > 0) || (i > 0 && !(layers[i].BaseGeopotentialAltitude > layers[i - 1].BaseGeopotentialAltitude)))
                {
                    throw new ArgumentException($"Layer {i} needs a positive temperature and a base above the previous layer's.", nameof(layers));
                }
            }

            tail = tail ?? Array.Empty<AtmosphereTailNode>();
            double previous = layeredTop;
            for (int i = 0; i < tail.Count; i++)
            {
                AtmosphereTailNode node = tail[i];
                if (!(node.Altitude > previous) || !(node.Pressure > 0) || !(node.Density > 0) || !(node.Temperature > 0))
                {
                    throw new ArgumentException($"Tail node {i} must lie above the previous one with positive state.", nameof(tail));
                }

                previous = node.Altitude;
            }

            if (!(layeredTop > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(layeredTop));
            }

            HasAtmosphere = true;
            Height = height;
            SeaLevelPressure = seaLevelPressure;
            GasConstant = gasConstant;
            HeatCapacityRatio = heatCapacityRatio;
            ReferenceGravity = referenceGravity;
            GeopotentialRadius = geopotentialRadius;
            Layers = layers;
            LayeredTop = layeredTop;
            Tail = tail;
            Entry = entry ?? EntryCorridor.None;
        }

        /// <summary>False for <see cref="None"/>.</summary>
        public bool HasAtmosphere { get; }

        /// <summary>Top of the atmosphere above the reference radius, m; 0 when airless. Vacuum at and above it.</summary>
        public double Height { get; }

        /// <summary>Pressure at altitude 0, Pa.</summary>
        public double SeaLevelPressure { get; }

        /// <summary>Specific gas constant, J/(kg·K).</summary>
        public double GasConstant { get; }

        /// <summary>Ratio of specific heats γ.</summary>
        public double HeatCapacityRatio { get; }

        /// <summary>g₀ of the hydrostatic equation, m/s².</summary>
        public double ReferenceGravity { get; }

        /// <summary>r₀ of the geopotential altitude, m.</summary>
        public double GeopotentialRadius { get; }

        /// <summary>The layered model's layers, bases ascending from geopotential 0.</summary>
        public IReadOnlyList<AtmosphereLayer> Layers { get; }

        /// <summary>Geometric altitude where the layered model ends and the tail begins, m.</summary>
        public double LayeredTop { get; }

        /// <summary>The upper-atmosphere tail's nodes, ascending, above <see cref="LayeredTop"/>.</summary>
        public IReadOnlyList<AtmosphereTailNode> Tail { get; }

        /// <summary>The entry interface and corridor (<see cref="EntryCorridor.None"/> without one).</summary>
        public EntryCorridor Entry { get; }

        /// <summary>
        /// The Sutton–Graves stagnation-heating constant k of this air, kg^½/m (Earth air 1.7415e-4, Sutton &amp; Graves, NASA TR R-376,
        /// 1971); 0 for none (and for <see cref="None"/>).
        /// </summary>
        public double StagnationHeatingConstant { get; }
    }
}

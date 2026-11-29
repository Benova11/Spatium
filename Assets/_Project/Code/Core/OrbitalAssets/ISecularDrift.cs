using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.OrbitalAssets
{
    /// <summary>
    /// The steady (secular) rates at which a perturbation turns an orbit, rad/s. The orbit keeps its size, shape and tilt to the equator;
    /// its plane turns about the body's <b>pole</b> and its ellipse turns in the plane.
    /// </summary>
    public readonly struct SecularRates
    {
        public SecularRates(double nodeRate, double apsisRate, double meanAnomalyRate)
        {
            NodeRate = nodeRate;
            ApsisRate = apsisRate;
            MeanAnomalyRate = meanAnomalyRate;
        }

        /// <summary>No drift: the two-body orbit.</summary>
        public static SecularRates None => default;

        /// <summary>dΩ/dt of the node on the body's equator, about the north pole, rad/s (negative = westward regression).</summary>
        public readonly double NodeRate;

        /// <summary>dω/dt of the argument of periapsis, in the orbit plane, rad/s.</summary>
        public readonly double ApsisRate;

        /// <summary>The change of the mean anomaly's rate <b>on top of</b> the two-body mean motion, rad/s.</summary>
        public readonly double MeanAnomalyRate;

        public bool IsNone => NodeRate == 0.0 && ApsisRate == 0.0 && MeanAnomalyRate == 0.0;
    }

    /// <summary>
    /// What slowly turns an asset's orbit beyond two-body motion — the swappable part of <see cref="AssetEphemeris"/>
    /// (<see cref="NoSecularDrift"/>: nothing; <see cref="J2SecularDrift"/>: the body's oblateness). Pure and thread-safe.
    /// </summary>
    public interface ISecularDrift
    {
        /// <summary>The rates for an orbit of <paramref name="elements"/> (J2000 ecliptic axes) about <paramref name="body"/>.</summary>
        SecularRates RatesOf(CelestialBodyDefinition body, OrbitalElements elements);
    }
}

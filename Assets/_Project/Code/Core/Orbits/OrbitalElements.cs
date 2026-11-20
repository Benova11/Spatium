using System;

namespace Spatium.Core.Orbits
{
    /// <summary>
    /// Classical (Keplerian) elements about a body, referred to the shared J2000 ecliptic axes. Angles in radians.
    /// <para>
    /// Conventions for the degenerate cases: an equatorial orbit (inclination 0 or π) has
    /// <see cref="LongitudeOfAscendingNode"/> = 0 and measures <see cref="ArgumentOfPeriapsis"/> from +X; a
    /// circular orbit has <see cref="ArgumentOfPeriapsis"/> = 0 and its mean anomaly is measured from the
    /// ascending node (or from +X when also equatorial). A hyperbola has a negative
    /// <see cref="SemiMajorAxis"/> and its mean anomaly is the hyperbolic one (M = e·sinh F − F).
    /// An exact parabola cannot be expressed here (a is infinite); use state vectors and
    /// <see cref="IOrbitMath.Propagate"/>, which handles every conic.
    /// </para>
    /// </summary>
    public readonly struct OrbitalElements : IEquatable<OrbitalElements>
    {
        /// <summary>a, m. Negative for a hyperbola.</summary>
        public readonly double SemiMajorAxis;

        /// <summary>e, dimensionless, ≥ 0.</summary>
        public readonly double Eccentricity;

        /// <summary>i, rad, in [0, π].</summary>
        public readonly double Inclination;

        /// <summary>Ω, rad, in [0, 2π).</summary>
        public readonly double LongitudeOfAscendingNode;

        /// <summary>ω, rad, in [0, 2π).</summary>
        public readonly double ArgumentOfPeriapsis;

        /// <summary>M at <see cref="Epoch"/>, rad.</summary>
        public readonly double MeanAnomalyAtEpoch;

        /// <summary>The simulation time (s since J2000) at which <see cref="MeanAnomalyAtEpoch"/> holds.</summary>
        public readonly double Epoch;

        public OrbitalElements(
            double semiMajorAxis,
            double eccentricity,
            double inclination,
            double longitudeOfAscendingNode,
            double argumentOfPeriapsis,
            double meanAnomalyAtEpoch,
            double epoch)
        {
            SemiMajorAxis = semiMajorAxis;
            Eccentricity = eccentricity;
            Inclination = inclination;
            LongitudeOfAscendingNode = longitudeOfAscendingNode;
            ArgumentOfPeriapsis = argumentOfPeriapsis;
            MeanAnomalyAtEpoch = meanAnomalyAtEpoch;
            Epoch = epoch;
        }

        /// <summary>True for an ellipse (e &lt; 1).</summary>
        public bool IsElliptic => Eccentricity < 1.0;

        /// <summary>The semi-latus rectum p = a(1 − e²), m (positive for ellipses and hyperbolas).</summary>
        public double SemiLatusRectum => SemiMajorAxis * (1.0 - Eccentricity * Eccentricity);

        public bool Equals(OrbitalElements other) =>
            SemiMajorAxis.Equals(other.SemiMajorAxis) && Eccentricity.Equals(other.Eccentricity) &&
            Inclination.Equals(other.Inclination) && LongitudeOfAscendingNode.Equals(other.LongitudeOfAscendingNode) &&
            ArgumentOfPeriapsis.Equals(other.ArgumentOfPeriapsis) && MeanAnomalyAtEpoch.Equals(other.MeanAnomalyAtEpoch) &&
            Epoch.Equals(other.Epoch);

        public override bool Equals(object obj) => obj is OrbitalElements other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(
            SemiMajorAxis, Eccentricity, Inclination, LongitudeOfAscendingNode, ArgumentOfPeriapsis, MeanAnomalyAtEpoch, Epoch);

        public static bool operator ==(OrbitalElements a, OrbitalElements b) => a.Equals(b);
        public static bool operator !=(OrbitalElements a, OrbitalElements b) => !a.Equals(b);

        public override string ToString() =>
            $"a={SemiMajorAxis:R} e={Eccentricity:R} i={Inclination:R} Ω={LongitudeOfAscendingNode:R} " +
            $"ω={ArgumentOfPeriapsis:R} M0={MeanAnomalyAtEpoch:R} @ {Epoch:R}";
    }
}

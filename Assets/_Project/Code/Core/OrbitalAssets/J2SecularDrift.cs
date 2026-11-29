using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.OrbitalAssets
{
    /// <summary>
    /// A body's oblateness for <see cref="J2SecularDrift"/> (immutable): the second zonal harmonic J₂ and the equatorial radius it is
    /// quoted with (the gravity field's reference radius, which need not be the body's drawing radius). The Earth (EGM96):
    /// J₂ = 1.08262668e-3, R = 6 378 137 m.
    /// </summary>
    public sealed class BodyOblateness
    {
        public BodyOblateness(BodyId body, double j2, double referenceRadius)
        {
            if (body.IsNone)
            {
                throw new ArgumentException("Oblateness belongs to a body.", nameof(body));
            }

            if (double.IsNaN(j2) || !(referenceRadius > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(referenceRadius), $"Oblateness of '{body}' needs a J2 and a positive reference radius.");
            }

            Body = body;
            J2 = j2;
            ReferenceRadius = referenceRadius;
        }

        public BodyId Body { get; }

        /// <summary>J₂, dimensionless.</summary>
        public double J2 { get; }

        /// <summary>The equatorial radius J₂ is quoted with, m.</summary>
        public double ReferenceRadius { get; }
    }

    /// <summary>
    /// The first-order secular effect of a body's oblateness (J₂) on a closed orbit — the averaged Lagrange planetary equations
    /// (Vallado, <i>Fundamentals of Astrodynamics</i>, §9.6; Brouwer 1959 to first order), with n = √(μ/a³), p = a(1 − e²) and
    /// i the inclination <b>to the body's equator</b>:
    /// <list type="bullet">
    /// <item>node: dΩ/dt = −(3/2)·n·J₂·(R/p)²·cos i — westward for a prograde orbit, eastward for a retrograde one (sun-synchronous);</item>
    /// <item>apsides: dω/dt = (3/4)·n·J₂·(R/p)²·(5cos²i − 1) — zero at the critical inclination 63.435°;</item>
    /// <item>mean anomaly: dM/dt − n = (3/4)·n·J₂·(R/p)²·√(1 − e²)·(3cos²i − 1).</item>
    /// </list>
    /// The record's elements are taken as mean elements. No short-period or long-period terms, no drag, no third body: what the map
    /// needs over a year (planes that regress, ground tracks that walk), not an orbit determination. An open orbit, and a body with no
    /// listed oblateness, has no drift. Thread-safe (read-only after construction).
    /// </summary>
    public sealed class J2SecularDrift : ISecularDrift
    {
        readonly Dictionary<BodyId, BodyOblateness> _oblateness = new Dictionary<BodyId, BodyOblateness>();

        /// <param name="oblateness">The oblate bodies (one entry each); a body not listed is a point mass.</param>
        public J2SecularDrift(IReadOnlyList<BodyOblateness> oblateness)
        {
            if (oblateness == null)
            {
                throw new ArgumentNullException(nameof(oblateness));
            }

            for (int i = 0; i < oblateness.Count; i++)
            {
                _oblateness.Add(oblateness[i].Body, oblateness[i]);
            }
        }

        public SecularRates RatesOf(CelestialBodyDefinition body, OrbitalElements elements)
        {
            double a = elements.SemiMajorAxis, e = elements.Eccentricity;
            if (!(a > 0) || !(e < 1.0) || !_oblateness.TryGetValue(body.Id, out BodyOblateness shape))
            {
                return SecularRates.None;
            }

            // cos i to the equator = (orbit normal) · (north pole); the normal of ecliptic elements is (sin i·sin Ω, −sin i·cos Ω, cos i).
            double sinI = System.Math.Sin(elements.Inclination);
            double cosEquatorial =
                sinI * System.Math.Sin(elements.LongitudeOfAscendingNode) * body.RotationAxis.X -
                sinI * System.Math.Cos(elements.LongitudeOfAscendingNode) * body.RotationAxis.Y +
                System.Math.Cos(elements.Inclination) * body.RotationAxis.Z;
            double cos2 = cosEquatorial * cosEquatorial;

            double shapeFactor = 1.0 - e * e;
            double ratio = shape.ReferenceRadius / (a * shapeFactor);
            double k = System.Math.Sqrt(body.GravitationalParameter / (a * a * a)) * shape.J2 * ratio * ratio;
            return new SecularRates(
                -1.5 * k * cosEquatorial,
                0.75 * k * (5.0 * cos2 - 1.0),
                0.75 * k * System.Math.Sqrt(shapeFactor) * (3.0 * cos2 - 1.0));
        }
    }
}

using System;
using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.OrbitalAssets;
using Spatium.Core.Orbits;

namespace Spatium.Tests.EditMode.Core.OrbitalAssets
{
    /// <summary>Coverage against geometry done by hand: one satellite overhead and its horizon circle.</summary>
    public sealed class AssetCoverageTests
    {
        const double Deg = AssetRig.Deg;
        const double Time = TestBodies.GameEpoch + 4321.0;
        const double Height = 550e3;

        /// <summary>
        /// A satellite at height h sees the ground at elevation ≥ ε out to the Earth-central angle λ = acos(R·cos ε / (R + h)) − ε
        /// (the triangle centre–ground–satellite: the angle at the ground is 90° + ε, so sin(angle at the satellite) = R·cos ε/(R + h)).
        /// R = 6 378 136.6 m, h = 550 km, ε = 10°: R·cos ε/(R + h) = 0.906616 → acos = 24.9566° → λ = 14.9566° = 0.261043 rad.
        /// </summary>
        const double HalfAngle = 0.261043;

        static readonly GeodeticCoordinate Under = new GeodeticCoordinate(20 * Deg, -75 * Deg, 0);

        /// <summary>A satellite standing over <see cref="Under"/> at <see cref="Time"/>, moving east (any velocity: only its position matters).</summary>
        static OrbitalAssetRecord Overhead(AssetRig rig)
        {
            Vector3d position = rig.Frames.SurfacePosition(TestBodies.Earth, new GeodeticCoordinate(Under.Latitude, Under.Longitude, Height), Time);
            Vector3d east = Vector3d.Cross(rig.Pole, position).Normalized;
            var state = new StateVector(position, east * System.Math.Sqrt(TestBodies.EarthMu / position.Magnitude));
            return rig.Recorder.FromState(rig.Registry.Reserve(1), "satellite", TestBodies.Earth, state, Time);
        }

        /// <summary>The ground point <paramref name="angle"/> away from <see cref="Under"/> along the bearing <paramref name="bearing"/> (great-circle destination).</summary>
        static GeodeticCoordinate Away(double angle, double bearing)
        {
            double lat = System.Math.Asin(System.Math.Sin(Under.Latitude) * System.Math.Cos(angle) +
                                          System.Math.Cos(Under.Latitude) * System.Math.Sin(angle) * System.Math.Cos(bearing));
            double lon = Under.Longitude + System.Math.Atan2(
                System.Math.Sin(bearing) * System.Math.Sin(angle) * System.Math.Cos(Under.Latitude),
                System.Math.Cos(angle) - System.Math.Sin(Under.Latitude) * System.Math.Sin(lat));
            return new GeodeticCoordinate(lat, lon, 0);
        }

        [Test]
        public void A_satellite_overhead_stands_at_ninety_degrees_and_at_the_mask_on_its_horizon_circle()
        {
            var rig = new AssetRig();
            OrbitalAssetRecord record = Overhead(rig);

            Assert.That(rig.Coverage.ElevationOf(record, Under, Time), Is.EqualTo(90 * Deg).Within(1e-7));
            Assert.That(rig.Ephemeris.SubPointOf(record, Time).Latitude, Is.EqualTo(Under.Latitude).Within(1e-12));
            Assert.That(rig.Ephemeris.SubPointOf(record, Time).Longitude, Is.EqualTo(Under.Longitude).Within(1e-12));
            for (int k = 0; k < 4; k++)
            {
                Assert.That(rig.Coverage.ElevationOf(record, Away(HalfAngle, k * 100 * Deg), Time), Is.EqualTo(10 * Deg).Within(2e-6), $"bearing {k * 100}°");
            }

            // On the geometric horizon (ε = 0): λ₀ = acos(R/(R + h)) = acos(0.920614) = 22.98405°.
            Assert.That(rig.Coverage.ElevationOf(record, Away(22.98405 * Deg, 1.0), Time), Is.EqualTo(0).Within(2e-6));
        }

        [Test]
        public void The_covered_fraction_counts_the_points_inside_the_horizon_circle()
        {
            var rig = new AssetRig();
            var records = new List<OrbitalAssetRecord>
            {
                // About the Moon, and passing through the same coordinates: not the Earth's, so it covers nothing here.
                rig.Recorder.FromOrbit(rig.Registry.Reserve(1), "probe", TestBodies.Moon, EquatorialOrbit.Circular(100e3, 20 * Deg, 0, 0), Time),
                Overhead(rig),
            };

            // Three inside the 10° circle (the point beneath, and two 0.2° inside the edge), five outside (0.2° beyond the edge, and far away).
            var points = new List<GeodeticCoordinate>
            {
                Under, Away(HalfAngle - 0.2 * Deg, 0.3), Away(HalfAngle - 0.2 * Deg, 3.3),
                Away(HalfAngle + 0.2 * Deg, 0.3), Away(HalfAngle + 0.2 * Deg, 3.3), Away(60 * Deg, 1), Away(120 * Deg, 2), Away(179 * Deg, 5),
            };
            var scratch = new StateVector[records.Count];
            Assert.That(rig.Coverage.CoveredFraction(TestBodies.Earth, records, points, 10 * Deg, Time, scratch), Is.EqualTo(3.0 / 8.0));

            // With no mask (ε = 0) the circle grows to 22.98°: the two just beyond the 10° edge join → 5 of 8.
            Assert.That(rig.Coverage.CoveredFraction(TestBodies.Earth, records, points, 0, Time, scratch), Is.EqualTo(5.0 / 8.0));

            // Warm, then: the batch form allocates nothing.
            long before = GC.GetAllocatedBytesForCurrentThread();
            double fraction = rig.Coverage.CoveredFraction(TestBodies.Earth, records, points, 10 * Deg, Time, scratch);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
            Assert.That(fraction, Is.EqualTo(0.375));
        }
    }
}

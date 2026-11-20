using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Simulation
{
    /// <summary>
    /// Brief §E Blocker 2 / §G E: the rails floor from the highest ground in the latitude band the orbit covers. Synthetic Moon:
    /// mare at +1 km within 10° of the equator, highlands at +10.8 km (LOLA's global maximum) elsewhere; margin 5 km.
    /// </summary>
    public sealed class RailsFloorBandTests
    {
        static readonly double Edge = 10.0 * MathD.DegreesToRadians;
        const double Mare = 1_000.0, Highland = 10_800.0;
        const double R = TestBodies.MoonRadius;

        RailsFloor _floor;

        [SetUp]
        public void SetUp() =>
            _floor = new RailsFloor(PlanarTestBodies.CreateCatalog(), new BandTerrain(Edge, Highland, Mare), RailsSettings.Default);

        /// <summary>At periapsis of an <paramref name="apo"/> × <paramref name="peri"/> km orbit inclined <paramref name="inclination"/> to the lunar equator.</summary>
        static VehicleState AtPeriapsis(double apo, double peri, double inclination)
        {
            double mu = TestBodies.MoonMu, rp = R + peri * 1000, ra = R + apo * 1000;
            double vp = System.Math.Sqrt(mu * (2 / rp - 2 / (rp + ra)));
            var along = new Vector3d(0, System.Math.Cos(inclination), System.Math.Sin(inclination));
            return new VehicleState { ReferenceBody = PlanarTestBodies.Moon, Position = new Vector3d(rp, 0, 0), Velocity = along * vp, Situation = Situation.Coasting };
        }

        [Test]
        public void The_descent_orbit_over_the_mare_band_stays_on_rails()
        {
            VehicleState low = AtPeriapsis(100, 15, 5.0 * MathD.DegreesToRadians);
            Assert.That(_floor.Radius(PlanarTestBodies.Moon, low.State), Is.EqualTo(R + Mare + RailsSettings.Default.SurfaceMargin).Within(1e-6), "floor(i) = R + max(|lat| ≤ i) + margin");
            Assert.That(_floor.Below(low), Is.EqualTo(WarpLimitReason.None), "100 × 15 km goes on rails (it never could under the global maximum)");
        }

        [Test]
        public void A_lower_or_more_inclined_orbit_does_not()
        {
            Assert.That(_floor.Below(AtPeriapsis(100, 2, 5.0 * MathD.DegreesToRadians)), Is.EqualTo(WarpLimitReason.NearSurface), "100 × 2 km");

            VehicleState polar = AtPeriapsis(100, 12, 80.0 * MathD.DegreesToRadians);
            Assert.That(_floor.Radius(PlanarTestBodies.Moon, polar.State), Is.EqualTo(R + Highland + RailsSettings.Default.SurfaceMargin).Within(1e-6), "the band reaches the highlands");
            Assert.That(_floor.Below(polar), Is.EqualTo(WarpLimitReason.NearSurface));
        }

        [Test]
        public void The_band_is_the_inclination_and_its_supplement_for_retrograde_orbits()
        {
            var prograde = new StateVector(new Vector3d(2e6, 0, 0), new Vector3d(0, 1_600 * System.Math.Cos(0.3), 1_600 * System.Math.Sin(0.3)));
            var retrograde = new StateVector(prograde.Position, new Vector3d(0, -prograde.Velocity.Y, prograde.Velocity.Z));
            Assert.That(OrbitLatitudeBand.MaxLatitude(prograde, Vector3d.UnitZ), Is.EqualTo(0.3).Within(1e-12));
            Assert.That(OrbitLatitudeBand.MaxLatitude(retrograde, Vector3d.UnitZ), Is.EqualTo(0.3).Within(1e-12));
        }
    }
}

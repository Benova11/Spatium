using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Terrain;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Planning
{
    /// <summary>
    /// The outbound planners' site geometry (S5 T8, one home): the deorbit from a circular lunar orbit against the Hohmann half-ellipse to the
    /// descent periapsis (vis-viva), at the stated lead of orbit angle before the pass; a site on the orbit's plane has zero crossrange and
    /// one at the orbit's pole a quarter of the body's circumference.
    /// </summary>
    public sealed class SitePassPlannerTests
    {
        static readonly BodyId Moon = TestBodies.Moon;

        static SitePassPlanner Planner(TestSimulation sim) => new SitePassPlanner(sim.OrbitMath, sim.Frames, sim.SiteReadouts, sim.Catalog, OutboundPlanningSettings.Default);

        [Test]
        public void The_deorbit_from_a_circular_orbit_is_the_Hohmann_burn_to_the_descent_periapsis_at_the_lead_before_the_pass()
        {
            var sim = TestSimulation.EarthAndMoon(TestLv9.Catalog(), new HeightFieldRegistry());
            double mu = TestBodies.MoonMu, r1 = TestBodies.MoonRadius + 100e3, r2 = TestBodies.MoonRadius + OutboundPlanningSettings.Default.DescentPeriapsis;
            var state = new StateVector(new Vector3d(r1, 0, 0), new Vector3d(0, System.Math.Sqrt(mu / r1), 0));
            double pass = 5000.0;

            double dv = Planner(sim).Deorbit(Moon, state, 0.0, pass, out double at);

            double hohmann = System.Math.Sqrt(mu * (2 / r1 - 2 / (r1 + r2))) - System.Math.Sqrt(mu / r1);
            double period = MathD.TwoPi * System.Math.Sqrt(r1 * r1 * r1 / mu);
            Assert.That(dv, Is.EqualTo(hohmann).Within(1e-3), "vis-viva: the apoapsis burn of the 100 × 15 km half-ellipse");
            Assert.That(at, Is.EqualTo(pass - OutboundPlanningSettings.Default.DeorbitLead / MathD.TwoPi * period).Within(1e-6));
        }

        [Test]
        public void A_site_on_the_plane_has_no_crossrange_and_one_at_its_pole_a_quarter_circumference()
        {
            var sim = TestSimulation.EarthAndMoon(TestLv9.Catalog(), new HeightFieldRegistry());
            SitePassPlanner planner = Planner(sim);
            var site = new SurfaceSite(Moon, 0.0, 0.0);
            Vector3d direction = sim.Frames.SurfacePosition(Moon, site.Coordinate, 0.0).Normalized;
            Vector3d inPlane = Vector3d.Cross(direction, new Vector3d(0, 0, 1)).Normalized;
            Vector3d normal = Vector3d.Cross(direction, inPlane).Normalized;

            Assert.That(planner.Crossrange(site, normal, 0.0), Is.EqualTo(0.0).Within(1e-6), "the plane contains the site");
            Assert.That(planner.Crossrange(site, direction, 0.0), Is.EqualTo(0.5 * System.Math.PI * TestBodies.MoonRadius).Within(1e-6), "the site at the plane's pole");
        }
    }
}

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
    /// one at the orbit's pole a quarter of the body's circumference. The lighting rule (S6 T11): at the reference site (0.7° N, 23.5° E) the Sun
    /// 11° up and rising stands due east and climbs 360°/29.53 d; 11° up and setting it stands due west, (180° − 2·11°)/360° of a synodic month
    /// later (the Sun's lunar declination ≤ 1.54° and the 0.7° latitude move both by ≲ 3°). Over it a retrograde equatorial pass flies due west,
    /// with the morning Sun behind it, and a prograde one flies due east into it; in the afternoon it is the other way round.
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

        const double Degree = MathD.DegreesToRadians, SynodicMonth = 29.530589 * 86400.0;

        [Test]
        public void The_Sun_behind_the_approach_is_the_morning_for_a_retrograde_pass_and_the_afternoon_for_a_prograde_one()
        {
            var sim = TestSimulation.EarthAndMoon(TestLv9.Catalog(), new HeightFieldRegistry());
            SitePassPlanner planner = Planner(sim);
            OutboundPlanningSettings settings = OutboundPlanningSettings.Default;
            var site = new SurfaceSite(Moon, 0.7 * Degree, 23.5 * Degree);
            Vector3d pole = sim.Frames.AngularVelocity(Moon).Normalized;
            double start = TestBodies.GameEpoch;

            double morning = planner.SunCrossing(site, start, settings.SunAim, -pole), afternoon = planner.SunCrossing(site, start, settings.SunAim, pole);

            // The Sun's place, hand-computed: due east rising, due west setting, (180° − 2·11°) of the lunar day between them.
            double rate = 360.0 * Degree / SynodicMonth;
            Assert.That(Elevation(sim, site, morning), Is.EqualTo(11 * Degree).Within(1e-6));
            Assert.That(Elevation(sim, site, morning + 3600) - Elevation(sim, site, morning), Is.EqualTo(rate * 3600).Within(0.05 * rate * 3600), "rising at 360°/29.53 d");
            Assert.That(sim.SiteReadouts.SunAzimuth(Moon, site.Latitude, site.Longitude, morning), Is.EqualTo(90 * Degree).Within(3 * Degree), "rising due east");
            Assert.That(Elevation(sim, site, afternoon), Is.EqualTo(11 * Degree).Within(1e-6));
            Assert.That(Elevation(sim, site, afternoon + 3600) - Elevation(sim, site, afternoon), Is.EqualTo(-rate * 3600).Within(0.05 * rate * 3600), "setting");
            Assert.That(sim.SiteReadouts.SunAzimuth(Moon, site.Latitude, site.Longitude, afternoon), Is.EqualTo(270 * Degree).Within(3 * Degree), "setting due west");
            double apart = (afternoon - morning) / 86400.0;
            apart = apart < 0 ? apart + SynodicMonth / 86400.0 : apart;
            Assert.That(apart, Is.EqualTo((180.0 - 22.0) / 360.0 * 29.530589).Within(0.25), "11° rising to 11° setting: (180° − 22°) of the lunar day");

            // The passes over the site at those times, and the rule: the Sun in the band and within the cone behind the approach.
            SitePass retroMorning = PassAt(sim, planner, site, morning, -pole), progradeMorning = PassAt(sim, planner, site, morning, pole);
            SitePass retroAfternoon = PassAt(sim, planner, site, afternoon, -pole), progradeAfternoon = PassAt(sim, planner, site, afternoon, pole);
            Assert.That(retroMorning.Time, Is.EqualTo(morning).Within(2.0), "the pass over the site, where the orbit was laid");
            Assert.That(retroMorning.Sun, Is.EqualTo(11 * Degree).Within(0.01 * Degree));
            Assert.That(retroMorning.SunOffTail, Is.LessThan(4 * Degree), "flying west with the Sun in the east: dead behind (≤ 3° + the 0.7° track tilt)");
            Assert.That(progradeMorning.SunOffTail, Is.GreaterThan(176 * Degree), "flying east into the sunrise: dead ahead");
            Assert.That(progradeAfternoon.SunOffTail, Is.LessThan(4 * Degree), "flying east with the Sun setting in the west: behind");
            Assert.That(retroAfternoon.SunOffTail, Is.GreaterThan(176 * Degree));
            Assert.That(settings.AcceptsLighting(retroMorning), Is.True, "the reference mission's geometry: accepted");
            Assert.That(settings.AcceptsLighting(progradeMorning), Is.False, "a morning pass flown into the Sun: rejected");
            Assert.That(settings.AcceptsLighting(progradeAfternoon), Is.True, "an afternoon pass with the Sun behind: accepted");
            Assert.That(settings.AcceptsLighting(retroAfternoon), Is.False);
        }

        static double Elevation(TestSimulation sim, in SurfaceSite site, double time) => sim.SiteReadouts.SunElevation(Moon, site.Latitude, site.Longitude, time);

        /// <summary>The pass of a circular 100 km orbit laid through the site at <paramref name="time"/>, its normal as near <paramref name="axis"/> as passes the site.</summary>
        static SitePass PassAt(TestSimulation sim, SitePassPlanner planner, in SurfaceSite site, double time, Vector3d axis)
        {
            double r = TestBodies.MoonRadius + 100e3;
            Vector3d up = sim.Frames.SurfacePosition(Moon, site.Coordinate, time).Normalized;
            Vector3d normal = (axis - up * Vector3d.Dot(axis, up)).Normalized;
            var over = new StateVector(up * r, Vector3d.Cross(normal, up) * System.Math.Sqrt(TestBodies.MoonMu / r));
            var passes = planner.Passes(site, sim.OrbitMath.Propagate(over, TestBodies.MoonMu, -3000.0), time - 3000.0, 6000.0);
            Assert.That(passes.Count, Is.EqualTo(1), "one pass in under a revolution");
            return passes[0];
        }
    }
}

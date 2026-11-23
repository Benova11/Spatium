using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Comms;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.VehicleSystems
{
    /// <summary>The map's shadow and LOS spans along a predicted patch (UX living-vehicle §3) against the brief's §9 LLO numbers.</summary>
    public sealed class PathSystemsSpansTests
    {
        const double Altitude = 100e3;

        /// <summary>
        /// Brief §9 / Wertz SMAD §5.1: a 100 km circular lunar orbit with the Sun in its plane (β 0) is in the Moon's cylinder shadow for
        /// f = (1/π)·acos(√(h² + 2Rh)/(R + h)) = 0.3945 of its 117.79 min — 46.47 min — once per revolution. 1 s (the search bisects to 0.1 ms; the
        /// Sun moves 0.06° per revolution).
        /// </summary>
        [Test]
        public void A_low_lunar_orbit_in_the_Sun_plane_spends_the_cylinder_fraction_in_shadow()
        {
            var rig = new SystemsRig(TestSystems.Omni(5));
            double t0 = rig.Sim.Universe.Time;
            Vector3d sun = rig.Sim.Ephemeris.StateRelativeTo(TestBodies.Sun, TestBodies.Moon, t0).Position.Normalized;
            List<SystemsSpan> spans = SpansOn(rig, sun, out double period);
            var shadows = spans.FindAll(s => s.Kind == SystemsSpanKind.Shadow);
            Assert.That(shadows.Count, Is.EqualTo(1), "one shadow per revolution (starting sunlit, nearest the Sun)");
            Assert.That(shadows[0].Body, Is.EqualTo(TestBodies.Moon));
            double r = TestBodies.MoonRadius + Altitude;
            double analytic = System.Math.Acos(System.Math.Sqrt(Altitude * Altitude + 2 * TestBodies.MoonRadius * Altitude) / r) / System.Math.PI * period;
            TestContext.WriteLine($"shadow {shadows[0].Duration / 60:F2} min of {period / 60:F2} (fraction {shadows[0].Duration / period:F4}; analytic {analytic / 60:F2})");
            Assert.That(analytic, Is.EqualTo(46.47 * 60).Within(1.0), "the brief's 46.47 min");
            Assert.That(period, Is.EqualTo(117.79 * 60).Within(1.0), "the brief's 117.79 min");
            Assert.That(shadows[0].Duration, Is.EqualTo(analytic).Within(1.0));
        }

        /// <summary>Brief §9: with the Earth in the orbit's plane the Moon hides every station for 46.47 min of each revolution (± 30 s: stations off the Earth's centre).</summary>
        [Test]
        public void A_low_lunar_orbit_holding_the_Earth_loses_the_signal_behind_the_Moon()
        {
            var rig = new SystemsRig(TestSystems.Omni(5));
            double t0 = rig.Sim.Universe.Time;
            Vector3d earth = rig.Sim.Ephemeris.StateRelativeTo(TestBodies.Earth, TestBodies.Moon, t0).Position.Normalized;
            List<SystemsSpan> spans = SpansOn(rig, earth, out double period);
            var lost = spans.FindAll(s => s.Kind == SystemsSpanKind.SignalLoss);
            Assert.That(lost.Count, Is.EqualTo(1), "one far-side pass");
            Assert.That(lost[0].Body, Is.EqualTo(TestBodies.Moon), "hidden by the Moon");
            TestContext.WriteLine($"LOS {lost[0].Duration / 60:F2} min of {period / 60:F2}");
            Assert.That(lost[0].Duration, Is.EqualTo(46.47 * 60).Within(30.0));
        }

        /// <summary>With the change budget spent inside the shadow (one change: the entry), the shadow is still returned, open to the window's end (review).</summary>
        [Test]
        public void A_walk_out_of_changes_inside_a_span_keeps_it_cut_at_the_end()
        {
            var rig = new SystemsRig(TestSystems.Omni(5));
            double t0 = rig.Sim.Universe.Time;
            Vector3d sun = rig.Sim.Ephemeris.StateRelativeTo(TestBodies.Sun, TestBodies.Moon, t0).Position.Normalized;
            var d = SystemsForecastSettings.Default;
            var oneChange = new SystemsForecastSettings(new[] { 3600.0, 86400.0 }, d.SamplesPerRevolution, d.Tolerance, d.MaxSampleStep, 1, d.ReadoutHorizon);
            List<SystemsSpan> spans = SpansOn(rig, sun, out double period, oneChange);
            var shadows = spans.FindAll(s => s.Kind == SystemsSpanKind.Shadow);
            Assert.That(shadows.Count, Is.EqualTo(1));
            Assert.That(shadows[0].CutEnd, Is.True, "cut, not an exit");
            Assert.That(shadows[0].End, Is.EqualTo(t0 + period).Within(1e-6), "to the window's end");
        }

        /// <summary>The box on a 100 km circular lunar orbit starting over <paramref name="toward"/>, the plane holding it and the ecliptic pole's cross; one revolution's spans.</summary>
        static List<SystemsSpan> SpansOn(SystemsRig rig, Vector3d toward, out double period, SystemsForecastSettings search = null)
        {
            double t0 = rig.Sim.Universe.Time, r = TestBodies.MoonRadius + Altitude, mu = TestBodies.MoonMu;
            Vector3d side = Vector3d.Cross(toward, Vector3d.UnitZ).Normalized;
            var state = new StateVector(toward * r, side * System.Math.Sqrt(mu / r));
            VehicleState v = rig.Sim.Factory.Create(SystemsRig.Blueprint(), new VehiclePlacement(TestBodies.Moon, state, QuaternionD.Identity, Vector3d.Zero,
                Situation.Coasting));
            period = 2 * System.Math.PI * System.Math.Sqrt(r * r * r / mu);
            var patch = new TrajectoryPatch(TestBodies.Moon, t0, t0 + period, state, state, default, default, default, default, -1);
            var query = new PathSystemsSpans(rig.Sim.Universe, rig.Sim.Gravity, rig.Sim.Sunlight, rig.Sim.Links,
                new VehiclePaths(rig.Sim.Gravity, rig.Sim.Frames, rig.Sim.Hold), CommsSettings.Default, search ?? SystemsForecastSettings.Default);
            var spans = new List<SystemsSpan>();
            query.Spans(v.Id, in patch, t0, t0 + period, spans);
            return spans;
        }
    }
}

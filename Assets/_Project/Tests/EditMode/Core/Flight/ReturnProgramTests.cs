using NUnit.Framework;
using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>
    /// The return programs' closed-form checks (M5 brief §A, §B, §D, §H): the plane rule's plane holds the site and the return's asymptote and
    /// turns with the body (prograde); the surface window's TEI from that plane is the coplanar v_p − v_c; the entry mass of the return stack is
    /// the capsule's (3,325 + 400 + 170 kg); and the entry predictor's equations against Allen–Eggers on an exponential atmosphere.
    /// </summary>
    public sealed class ReturnProgramTests
    {
        const double Deg = MathD.DegreesToRadians, G0 = PhysicalConstants.StandardGravity, FlatRadius = 1e9;

        [Test]
        public void The_plane_rule_holds_the_site_and_the_asymptote_and_the_window_is_open()
        {
            TestSimulation sim = TestSimulation.Earth();
            var site = new GeodeticCoordinate(0.7 * Deg, 23.5 * Deg, 0);
            double t = sim.Universe.Time;
            Vector3d up = sim.Frames.SurfacePosition(TestBodies.Moon, site, t).Normalized;
            Vector3d normal = sim.PlaneRule.PlaneNormal(TestBodies.Moon, up, t);
            Vector3d asymptote = sim.PlaneRule.Asymptote(TestBodies.Moon, t);
            Assert.That(System.Math.Abs(Vector3d.Dot(normal, up)), Is.LessThan(1e-12), "the site in the plane");
            Assert.That(System.Math.Abs(Vector3d.Dot(normal, asymptote)), Is.LessThan(1e-12), "v̂∞ in the plane");
            Assert.That(Vector3d.Dot(normal, sim.Frames.AngularVelocity(TestBodies.Moon)), Is.GreaterThan(0), "prograde");

            var samples = new SurfaceLaunchSample[48];
            SurfaceLaunchWindowReadout window = sim.SurfaceWindow.Sample(TestBodies.Moon, site, t, 3600.0, samples);
            double r = TestBodies.MoonRadius + 100e3, mu = TestBodies.MoonMu;
            sim.Asymptote.TryGet(TestBodies.Moon, t + sim.SurfaceAscentSettings.TeiDelay, sim.ReturnSettings.ReturnTime, out Vector3d excess);
            double coplanar = System.Math.Sqrt(excess.SqrMagnitude + 2 * mu / r) - System.Math.Sqrt(mu / r);
            TestContext.WriteLine($"now: plane {window.Now.PlaneInclination / Deg:F2}° to the Moon's orbit, TEI {window.Now.TeiDeltaV:F1} m/s; due east " +
                                  $"{window.Now.DueEastOutOfPlane / Deg:F2}° out, {window.Now.DueEastTeiDeltaV:F1} m/s; best due-east in {window.TimeToInPlane / 3600:F0} h");
            Assert.That(window.Now.OutOfPlane, Is.LessThan(1e-9), "the plane error now: none under the rule");
            Assert.That(window.Now.TeiDeltaV, Is.EqualTo(coplanar).Within(1e-6), "coplanar TEI = v_p − v_c");
        }

        [Test]
        public void The_entry_mass_is_what_no_separation_drops()
        {
            PartCatalog parts = TestLv9.Catalog();
            TestSimulation sim = TestSimulation.Earth(parts);
            VehicleState stack = sim.Spawn(TestLv9.ReturnStack(parts), new Vector3d(TestBodies.EarthRadius + 400e3, 0, 0), new Vector3d(0, 7600, 0),
                QuaternionD.Identity, Situation.Flying);
            Assert.That(new Spatium.Core.Planning.EntryMass(sim.Stages, parts).Of(stack), Is.EqualTo(TestLv9.CapsuleDry + TestSystems.CapsuleRcs + 400 + TestLv9.AblatorMass).Within(1e-9),
                "capsule (M6: + 3.2 kg LiOH, its 60 kg RCS in tanks) + shield + ablator");
        }

        /// <summary>
        /// Allen–Eggers (brief §H): a ballistic body (L/D 0) of β 600 entering an isothermal exponential atmosphere (ρ₀ 1.225, H 7,200 m) at
        /// 7,000 m/s and −30° with no gravity: n_max = V²sin|γ|/(2eH)/g₀ = 63.8 g. The predictor (μ ≈ 0, rotation ≈ 0: a 1e15 s day; a 10⁶ km radius for the flat Earth of the closed form — on the real radius the
        /// path's curvature alone shallows γ by ≈ 2° to the peak, −4 %) to 1 %.
        /// </summary>
        [Test]
        public void The_entry_predictor_meets_Allen_Eggers()
        {
            var earth = new BodyId("earth");
            var catalog = new BodyCatalog(new[]
            {
                new CelestialBodyDefinition(earth, "Earth", BodyId.None, 1.0, FlatRadius, 1e15, 0.0, Vector3d.UnitZ, default, TestBodies.EarthAtmosphere()),
            });
            var model = new EntryTrajectoryModel(catalog, new Exponential(), new EntryGuidanceSettings(0.05 * G0, 5, 5, 1, 0.05, 20000, 4, 0, 1.0, 1000.0,
                170 * Deg, 8 * G0, 15 * Deg, 2 * Deg, 6 * Deg, 5e6, 20 * Deg, 10 * Deg, 65 * Deg, 7800));
            EntryModelResult result = model.Predict(new EntryModelState(earth, FlatRadius + 120e3, 7000, -30 * Deg, 0, 0),
                new EntryModelVehicle(600, 0, 0, 0, 0));
            double expected = 7000.0 * 7000.0 * System.Math.Sin(30 * Deg) / (2 * System.Math.E * 7200.0) / G0;
            TestContext.WriteLine($"peak {result.PeakAcceleration / G0:F2} g (Allen–Eggers {expected:F2} g), {result.Steps} steps");
            Assert.That(result.PeakAcceleration / G0, Is.EqualTo(expected).Within(1).Percent);
        }

        sealed class Exponential : IAtmosphereModel
        {
            public AtmosphereSample At(BodyId body, double altitude) => new AtmosphereSample(1.225 * System.Math.Exp(-altitude / 7200.0), 0, 0, 0);
        }
    }
}

using NUnit.Framework;
using Spatium.Core.Comms;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.VehicleSystems
{
    /// <summary>Communications against the M6 brief's §9 reference values (area 3).</summary>
    public sealed class CommsTests
    {
        /// <summary>Brief §9: light time 1.28338 s at 384,748 km (1e-9 rel); free-space loss 211.00 dB at 2.2 GHz; HGA 23.74 dBi; ground 55.7; HGA C/N₀ 87.0 dB-Hz.</summary>
        [Test]
        public void The_link_budget_meets_the_briefs_numbers()
        {
            Assert.That(LinkBudget.LightTime(384748e3), Is.EqualTo(1.28338).Within(5e-6), "the brief's 1.28338 s, to its five decimals");
            double loss = LinkBudget.FreeSpaceLoss(384748e3, 2.2e9);
            Assert.That(loss, Is.EqualTo(211.00).Within(0.01));
            Assert.That(TestSystems.HighGain().Gain, Is.EqualTo(23.74).Within(0.01));
            double ground = LinkBudget.ApertureGain(34, 0.6, 2.2e9);
            Assert.That(ground, Is.EqualTo(55.7).Within(0.05));
            Assert.That(LinkBudget.CarrierToNoise(20, TestSystems.HighGain().Gain, ground, loss, 3, 100), Is.EqualTo(87.0).Within(0.1), "HGA C/N0");
            Assert.That(LinkBudget.CarrierToNoise(5, 0, ground, loss, 3, 100), Is.EqualTo(57.2).Within(0.1), "capsule omni C/N0");
        }

        /// <summary>
        /// S6 astrodynamics review W1: a vehicle landed below the lunar datum (the Apollo 11 site, 0.7° N 23.5° E, 1,900 m under the
        /// 1,737.4 km sphere) is not occulted by the Moon it stands on — with an Earth station seeing it above the station's 10° mask and the
        /// station 10° or more above the vehicle's horizon, it has a link; the same vehicle on the far side (203.5° E) has none, hidden by the Moon.
        /// </summary>
        [Test]
        public void A_vehicle_landed_below_the_lunar_datum_keeps_its_link_on_the_near_side()
        {
            var rig = new SystemsRig(TestSystems.Omni(5));
            double t = rig.Sim.Universe.Time;
            Vector3d near = rig.Sim.Frames.SurfacePosition(TestBodies.Moon, new Spatium.Core.Bodies.GeodeticCoordinate(0.7 * MathD.DegreesToRadians,
                23.5 * MathD.DegreesToRadians, -1900), t);
            Vector3d far = rig.Sim.Frames.SurfacePosition(TestBodies.Moon, new Spatium.Core.Bodies.GeodeticCoordinate(0.7 * MathD.DegreesToRadians,
                203.5 * MathD.DegreesToRadians, -1900), t);
            Assert.That(near.Magnitude, Is.LessThan(TestBodies.MoonRadius), "below the datum");

            // A time at which some Earth station sees the near-side vehicle above its 10° mask and is itself 10° above the vehicle's horizon.
            bool found = false;
            for (int hour = 0; hour < 48 && !found; hour++)
            {
                double at = t + hour * 3600.0;
                near = rig.Sim.Frames.SurfacePosition(TestBodies.Moon, new Spatium.Core.Bodies.GeodeticCoordinate(0.7 * MathD.DegreesToRadians, 23.5 * MathD.DegreesToRadians, -1900), at);
                Vector3d moon = rig.Sim.Ephemeris.StateRelativeTo(TestBodies.Moon, TestBodies.Earth, at).Position;
                foreach (Spatium.Core.Bodies.GroundStationDefinition station in rig.Sim.Catalog.Get(TestBodies.Earth).GroundStations)
                {
                    Vector3d site = rig.Sim.Frames.SurfacePosition(TestBodies.Earth, station.Location, at), line = moon + near - site;
                    double seenByStation = System.Math.Asin(Vector3d.Dot(line.Normalized, site.Normalized));
                    double seenByVehicle = System.Math.Asin(Vector3d.Dot(-line.Normalized, near.Normalized));
                    if (seenByStation > 10 * MathD.DegreesToRadians + 1e-3 && seenByVehicle > 10 * MathD.DegreesToRadians)
                    {
                        found = true;
                        t = at;
                    }
                }
            }

            Assert.That(found, Is.True, "a station in view within two days");
            VehicleState v = rig.Sim.Factory.Create(SystemsRig.Blueprint(), new VehiclePlacement(TestBodies.Moon,
                new Spatium.Core.Orbits.StateVector(near, Vector3d.Zero), QuaternionD.Identity, Vector3d.Zero, Situation.Landed));
            far = rig.Sim.Frames.SurfacePosition(TestBodies.Moon, new Spatium.Core.Bodies.GeodeticCoordinate(0.7 * MathD.DegreesToRadians, 203.5 * MathD.DegreesToRadians, -1900), t);
            LinkState nearLink = rig.Sim.Links.Evaluate(v, TestBodies.Moon, near, t), farLink = rig.Sim.Links.Evaluate(v, TestBodies.Moon, far, t);
            Assert.That(nearLink.Tier, Is.Not.EqualTo(LinkTier.None), "the near side below the datum has a link");
            Assert.That(farLink.Tier, Is.EqualTo(LinkTier.None), "the far side has none");
            Assert.That(farLink.Occulter, Is.EqualTo(TestBodies.Moon), "hidden by the Moon");
        }

        /// <summary>
        /// Brief §9: in a 100 km lunar orbit whose plane holds the Earth, the Moon hides every station for 46.47 min of each 117.8 min revolution
        /// (± 30 s: the stations sit off the Earth's centre).
        /// </summary>
        [Test]
        public void The_Moon_hides_the_stations_for_the_far_side_arc()
        {
            var rig = new SystemsRig(TestSystems.Omni(5));
            double t0 = rig.Sim.Universe.Time, r = TestBodies.MoonRadius + 100e3, mu = TestBodies.MoonMu, rate = System.Math.Sqrt(mu / (r * r * r));
            Vector3d earth = rig.Sim.Ephemeris.StateRelativeTo(TestBodies.Earth, TestBodies.Moon, t0).Position.Normalized;
            Vector3d side = Vector3d.Cross(earth, Vector3d.UnitZ).Normalized;
            VehicleState v = rig.Sim.Factory.Create(SystemsRig.Blueprint(), new VehiclePlacement(TestBodies.Moon,
                new Spatium.Core.Orbits.StateVector(earth * r, side * System.Math.Sqrt(mu / r)), QuaternionD.Identity, Vector3d.Zero, Situation.Coasting));
            double period = 2 * System.Math.PI / rate;
            rig.Sim.Systems.Advance(v, t0, period);
            var lost = rig.Sim.Events.Systems.FindAll(e => e.Kind == VehicleSystemEventKind.SignalLost);
            var acquired = rig.Sim.Events.Systems.FindAll(e => e.Kind == VehicleSystemEventKind.SignalAcquired);
            Assert.That(lost.Count, Is.EqualTo(1), "one far-side pass");
            Assert.That(lost[0].Body, Is.EqualTo(TestBodies.Moon), "hidden by the Moon");
            Assert.That(acquired.Count, Is.EqualTo(1));
            double los = acquired[0].Time - lost[0].Time;
            TestContext.WriteLine($"LOS {los / 60:F2} min of {period / 60:F2}");
            Assert.That(los, Is.EqualTo(46.47 * 60).Within(30.0), "brief: 46.47 min");
        }
    }
}

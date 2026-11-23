using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Power;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.VehicleSystems
{
    /// <summary>Electrical power against the M6 brief's §9 reference values (area 1).</summary>
    public sealed class PowerTests
    {
        const double Degree = MathD.DegreesToRadians;

        /// <summary>A circular orbit r(t) about <see cref="Body"/> through <see cref="E1"/> at t₀, moving toward <see cref="E2"/>.</summary>
        sealed class CircularPath : IVehiclePath
        {
            public BodyId Body { get; set; }
            public double Radius, Rate, T0;
            public Vector3d E1, E2;

            public Vector3d PositionAt(double time) =>
                (E1 * System.Math.Cos(Rate * (time - T0)) + E2 * System.Math.Sin(Rate * (time - T0))) * Radius;

            public double SampleStep(int samples) => 2 * System.Math.PI / Rate / samples;
        }

        struct Shadow : ITimeSignal
        {
            public ISunlight Sun;
            public IVehiclePath Path;

            public int StateAt(double time) => Sun.At(Path.Body, Path.PositionAt(time), time).Sunlit ? 1 : 0;
        }

        /// <summary>
        /// Brief §9: the cylindrical shadow's eclipse fraction on a circular orbit, against Wertz (SMAD §5.1)
        /// f = (1/π)·acos(√(h² + 2Rh)/((R + h)·cos β)): LEO 200 km β 0 → 0.4213 (37.28 of 88.494 min), β 50° → 0.3757, β 76° → 0
        /// (β* 75.835°); LLO 100 km β 0 → 0.3945 (46.47 of 117.791 min). 1e-4.
        /// </summary>
        [TestCase("earth", 200e3, 0.0, 0.4213)]
        [TestCase("earth", 200e3, 50.0, 0.3757)]
        [TestCase("earth", 200e3, 76.0, 0.0)]
        [TestCase("moon", 100e3, 0.0, 0.3945)]
        public void The_eclipse_fraction_is_the_cylinder_rule(string bodyName, double altitude, double betaDegrees, double expected)
        {
            var rig = new SystemsRig();
            var body = new BodyId(bodyName);
            CelestialBodyDefinition definition = rig.Sim.Catalog.Get(body);
            double t0 = TestBodies.GameEpoch, r = definition.Radius + altitude, rate = System.Math.Sqrt(definition.GravitationalParameter / (r * r * r));
            Vector3d s = rig.Sim.Ephemeris.StateRelativeTo(TestBodies.Sun, body, t0).Position.Normalized;
            Vector3d u = Vector3d.Cross(s, Vector3d.UnitZ).Normalized, w = Vector3d.Cross(s, u);
            double beta = betaDegrees * Degree;
            Vector3d h = s * System.Math.Sin(beta) + w * System.Math.Cos(beta);
            // Start at the point nearest the Sun (sunlit), then find the shadow's entry and exit within one revolution.
            Vector3d e1 = (s - h * Vector3d.Dot(s, h)).Normalized;
            var path = new CircularPath { Body = body, Radius = r, Rate = rate, T0 = t0, E1 = e1, E2 = Vector3d.Cross(h, e1) };
            var shadow = new Shadow { Sun = rig.Sim.Sunlight, Path = path };
            double period = 2 * System.Math.PI / rate, step = period / 720;
            double fraction = 0;
            if (TransitionSearch.First(ref shadow, 1, t0, t0 + period, step, 1e-4, out double entry))
            {
                Assert.That(TransitionSearch.First(ref shadow, 0, entry, t0 + period, step, 1e-4, out double exit), Is.True);
                fraction = (exit - entry) / period;
            }

            double analytic = System.Math.Abs(beta) >= System.Math.Asin(definition.Radius / r) ? 0
                : System.Math.Acos(System.Math.Sqrt(altitude * altitude + 2 * definition.Radius * altitude) / (r * System.Math.Cos(beta))) / System.Math.PI;
            TestContext.WriteLine($"{bodyName} {altitude / 1000} km β {betaDegrees}°: {fraction:F5} (Wertz {analytic:F5}, brief {expected}); {fraction * period / 60:F2} of {period / 60:F3} min");
            // 1e-4 (brief §9); 2e-4 off β 0, where the Sun's 0.06° per revolution moves β, and f by ≈ 0.16 per rad of β at 50° (the closed form holds β fixed).
            double tolerance = betaDegrees == 0 ? 1e-4 : 2e-4;
            Assert.That(fraction, Is.EqualTo(expected).Within(tolerance), "brief §9");
            Assert.That(fraction, Is.EqualTo(analytic).Within(tolerance), "Wertz's closed form");
        }

        /// <summary>Brief §9: a wing gives 1,361 × 6.0 × 0.255 = 2,082.3 W at ψ 90° at 1 AU, × sin ψ (here the model's ψ 30° on the vehicle's attitude).</summary>
        [Test]
        public void A_wing_gives_its_area_times_efficiency_times_the_flux_times_sin_psi()
        {
            var rig = new SystemsRig(new SolarPanelModuleDefinition(6.0, 0.255, Vector3d.UnitX, 0, 0), new BatteryModuleDefinition(1e7, 1e4));
            // The boom (part +X) 30° off the Sun line.
            VehicleState v = rig.Orbit(TestBodies.EarthRadius + 400e3, Vector3d.UnitX, Vector3d.UnitY, QuaternionD.AxisAngle(Vector3d.UnitZ, 30 * Degree));
            var sun = new SunState(true, BodyId.None, Vector3d.UnitX, 1361.0);
            PowerBalance balance = rig.Sim.PowerModel.Balance(v, rig.Sim.Universe.Time, in sun);
            Assert.That(new SolarPanelModuleDefinition(6.0, 0.255, Vector3d.UnitX, 0, 0).Output(1361, 1), Is.EqualTo(2082.33).Within(1e-9).Percent);
            Assert.That(balance.Generation, Is.EqualTo(1361 * 6.0 * 0.255 * 0.5).Within(1e-9).Percent, "× sin 30°");
        }

        /// <summary>
        /// Brief §9: no generation, 1.6 kW from 10.5 kWh, floor 10 %, η_d 0.95: the bus dies at 9.45 kWh × 0.95 / 1.6 kW = 20,199 s (±1 s). The
        /// forecast stops warp an hour before it (the 24 h lead is already past), then at it.
        /// </summary>
        [Test]
        public void The_bus_dies_at_the_floor_and_the_forecast_stops_an_hour_before_and_at_it()
        {
            var rig = new SystemsRig(new BatteryModuleDefinition(10.5 * 3.6e6, 5000), TestSystems.Loads(new LoadEntry(1600, LoadCondition.Always, LoadPhase.Any)));
            VehicleState v = rig.Orbit(TestBodies.EarthRadius + 400e3, Vector3d.UnitX, Vector3d.UnitY, QuaternionD.Identity);
            double t0 = rig.Sim.Universe.Time, expected = 0.9 * 10.5 * 3.6e6 * 0.95 / 1600;
            Assert.That(expected, Is.EqualTo(20199).Within(1.0), "the brief's number");

            Assert.That(rig.Sim.Systems.NextStop(v, t0, 30000, out SystemStop first), Is.True);
            Assert.That(first.Time - t0, Is.EqualTo(expected - 3600).Within(1.0), "the 1 h lead");
            Assert.That(first.Reason.Subject, Is.EqualTo(VehicleSystemEventKind.BusDead));
            Assert.That(rig.Energy(v), Is.EqualTo(10.5 * 3.6e6).Within(1e-6), "the forecast leaves the state as it was");
            rig.Sim.Systems.Advance(v, t0, first.Time - t0);
            Assert.That(rig.Sim.Systems.NextStop(v, first.Time, 30000, out SystemStop second), Is.True);
            Assert.That(second.Time - t0, Is.EqualTo(expected).Within(1.0), "at the bus's death");

            rig.Sim.Systems.Advance(v, first.Time, 30000 - (first.Time - t0));
            VehicleSystemEvent dead = rig.Sim.Events.Systems.Find(e => e.Kind == VehicleSystemEventKind.BusDead);
            Assert.That(dead.Time - t0, Is.EqualTo(expected).Within(1.0));
            Assert.That(dead.Cause, Is.EqualTo((int)PowerShortfall.BatteryAlone));
            Assert.That(v.Systems.BusUp, Is.False);
            Assert.That(rig.Energy(v), Is.EqualTo(0.1 * 10.5 * 3.6e6).Within(1e-3), "held at the floor: nothing draws with the bus dead");
        }
    }
}

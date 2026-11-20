using NUnit.Framework;
using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Atmosphere
{
    /// <summary>
    /// The Earth's air against the published US Standard Atmosphere 1976 table (NOAA-S/T 76-1562; values as tabulated by
    /// Public Domain Aeronautical Software, "1976 Standard Atmosphere, 0–1000 km", 5 km grid, geometric altitude).
    /// </summary>
    public sealed class AtmosphereTests
    {
        static readonly LayeredAtmosphereModel Model = new LayeredAtmosphereModel(TestBodies.CreateCatalog());

        // z km, T K, p Pa, ρ kg/m³ — every layer of the 1976 model is crossed.
        [TestCase(0, 288.150, 1.0132e5, 1.2250e0)]
        [TestCase(5, 255.676, 5.4048e4, 7.3643e-1)]
        [TestCase(10, 223.252, 2.6500e4, 4.1351e-1)]
        [TestCase(15, 216.650, 1.2112e4, 1.9476e-1)]
        [TestCase(20, 216.650, 5.5293e3, 8.8910e-2)]
        [TestCase(25, 221.552, 2.5492e3, 4.0084e-2)]
        [TestCase(30, 226.509, 1.1970e3, 1.8410e-2)]
        [TestCase(35, 236.513, 5.7459e2, 8.4634e-3)]
        [TestCase(40, 250.350, 2.8714e2, 3.9957e-3)]
        [TestCase(45, 264.164, 1.4910e2, 1.9663e-3)]
        [TestCase(50, 270.650, 7.9779e1, 1.0269e-3)]
        [TestCase(55, 260.771, 4.2525e1, 5.6810e-4)]
        [TestCase(60, 247.021, 2.1959e1, 3.0968e-4)]
        [TestCase(65, 233.292, 1.0930e1, 1.6321e-4)]
        [TestCase(70, 219.585, 5.2209e0, 8.2829e-5)]
        [TestCase(75, 208.399, 2.3881e0, 3.9921e-5)]
        [TestCase(80, 198.639, 1.0525e0, 1.8458e-5)]
        public void Layered_model_matches_the_1976_table_within_half_a_percent(double km, double temperature, double pressure, double density)
        {
            AtmosphereSample air = Model.At(TestBodies.Earth, km * 1000);
            Assert.That(air.Temperature, Is.EqualTo(temperature).Within(0.5).Percent, "T");
            Assert.That(air.Pressure, Is.EqualTo(pressure).Within(0.5).Percent, "p");
            Assert.That(air.Density, Is.EqualTo(density).Within(0.5).Percent, "ρ");
        }

        [Test]
        public void Sea_level_speed_of_sound_is_340_29_m_s()
        {
            Assert.That(Model.At(TestBodies.Earth, 0).SpeedOfSound, Is.EqualTo(340.29).Within(0.01));
        }

        /// <summary>
        /// The tail above 86 km is log-linear in ρ and p between the table's nodes at 90, 100, …, 140 km (joined to the layered
        /// model at 86 km): exact at the nodes (100/120/140 km) and, at the 5 km points between them, within the fit error
        /// stated on <see cref="TestBodies.EarthAtmosphere"/>: ρ ≤ 8.3 %, p ≤ 6.4 % (worst at 115 km, where the 1976
        /// temperature rises fastest).
        /// </summary>
        [TestCase(95, 1.3873e-6, 7.5775e-2, 0.2, 1.5)]
        [TestCase(100, 5.6044e-7, 3.2012e-2, 0.01, 0.01)]
        [TestCase(105, 2.3325e-7, 1.4423e-2, 0.2, 5.0)]
        [TestCase(115, 4.2794e-8, 4.0037e-3, 8.5, 6.5)]
        [TestCase(120, 2.2199e-8, 2.5366e-3, 0.01, 0.01)]
        [TestCase(125, 1.2918e-8, 1.7360e-3, 4.2, 2.7)]
        [TestCase(135, 5.4647e-9, 9.3569e-4, 2.3, 1.5)]
        [TestCase(139.999, 3.8313e-9, 7.2029e-4, 0.01, 0.01)]
        public void Tail_follows_the_1976_table_within_the_stated_fit_error(double km, double density, double pressure, double densityPercent, double pressurePercent)
        {
            AtmosphereSample air = Model.At(TestBodies.Earth, km * 1000);
            Assert.That(air.Density, Is.EqualTo(density).Within(densityPercent).Percent, "ρ");
            Assert.That(air.Pressure, Is.EqualTo(pressure).Within(pressurePercent).Percent, "p");
        }

        [Test]
        public void Vacuum_at_and_above_the_atmosphere_height_and_on_an_airless_body()
        {
            Assert.That(Model.At(TestBodies.Earth, 140000).HasAir, Is.False);
            Assert.That(Model.At(TestBodies.Earth, 400000).Density, Is.EqualTo(0));
            Assert.That(Model.At(TestBodies.Moon, 0).Pressure, Is.EqualTo(0));
            Assert.That(Model.At(TestBodies.Earth, 139990).HasAir, Is.True);
        }

        /// <summary>The layered model hands over to the tail at 86 km without a step in ρ, p or T (1e-9 relative, 1 µm either side).</summary>
        [Test]
        public void The_profile_is_continuous_where_the_tail_joins_at_86_km()
        {
            double top = TestBodies.EarthAtmosphere().LayeredTop;
            AtmosphereSample below = Model.At(TestBodies.Earth, top - 1e-6), above = Model.At(TestBodies.Earth, top + 1e-6);
            Assert.That(top, Is.EqualTo(86000).Within(1), "the 1976 model's layered top");
            Assert.That(above.Density, Is.EqualTo(below.Density).Within(1e-9 * below.Density), "ρ");
            Assert.That(above.Pressure, Is.EqualTo(below.Pressure).Within(1e-9 * below.Pressure), "p");
            Assert.That(above.Temperature, Is.EqualTo(below.Temperature).Within(1e-9 * below.Temperature), "T");
        }

        /// <summary>
        /// Below 86 km the air is in hydrostatic balance under the inverse-square gravity the geopotential altitude encodes:
        /// dp/dz = −ρ·g₀·(r₀/(r₀ + z))², checked by a central difference (±1 m) inside each layer to 1e-6.
        /// </summary>
        [TestCase(3000.0)]
        [TestCase(15000.0)]
        [TestCase(25000.0)]
        [TestCase(40000.0)]
        [TestCase(49500.0)]
        [TestCase(60000.0)]
        [TestCase(80000.0)]
        public void Below_86_km_the_air_is_hydrostatic(double altitude)
        {
            AtmosphereDefinition earth = TestBodies.EarthAtmosphere();
            double r0 = earth.GeopotentialRadius;
            double slope = (Model.At(TestBodies.Earth, altitude + 1).Pressure - Model.At(TestBodies.Earth, altitude - 1).Pressure) / 2;
            double expected = -Model.At(TestBodies.Earth, altitude).Density * earth.ReferenceGravity * System.Math.Pow(r0 / (r0 + altitude), 2);
            Assert.That(slope, Is.EqualTo(expected).Within(1e-6 * System.Math.Abs(expected)));
        }

        /// <summary>The isothermal layer (11–20 km geopotential, 216.65 K): a = √(γRT) = 295.07 m/s throughout.</summary>
        [TestCase(11100.0)]
        [TestCase(15000.0)]
        [TestCase(20000.0)]
        public void The_speed_of_sound_in_the_tropopause_layer_is_295_07_m_s(double altitude)
        {
            Assert.That(Model.At(TestBodies.Earth, altitude).SpeedOfSound, Is.EqualTo(295.07).Within(0.01));
        }

        [Test]
        public void Telemetry_on_the_pad_reports_the_sea_level_thrust_and_thrust_to_weight()
        {
            TestSimulation sim = TestSimulation.Earth();
            VehicleState lv1 = sim.SpawnOnPad(TestVehicles.Lv1(), TestVehicles.Cape);
            sim.Input(lv1, 1, Spatium.Core.Flight.AttitudeMode.StabilityAssist, Vector3d.Zero, 1);
            sim.Steps(100); // 2 s: the boosters (1.5 s spool) are at full throttle; the clamps still hold.

            sim.Telemetry.TryGet(lv1.Id, out VehicleTelemetrySnapshot telemetry);
            double seaLevel = 9 * TestVehicles.Lv1BoosterThrust * TestVehicles.Lv1BoosterIspSl / TestVehicles.Lv1BoosterIspVac;
            Assert.That(lv1.Situation, Is.EqualTo(Situation.Prelaunch));
            Assert.That(telemetry.Thrust, Is.EqualTo(seaLevel).Within(0.1).Percent, "ambient pressure reaches telemetry");
            Assert.That(telemetry.ThrustToWeight, Is.EqualTo(telemetry.Thrust / (telemetry.Mass * telemetry.LocalGravity)).Within(1e-9).Percent, "thrust-to-weight on that thrust");
        }

        [Test]
        public void At_sea_level_the_booster_gives_its_vacuum_thrust_times_Isp_sl_over_Isp_vac()
        {
            var catalog = TestBodies.CreateCatalog();
            var ambient = new AtmosphericAmbient(catalog, new LayeredAtmosphereModel(catalog));
            double pressure = ambient.PressureAt(TestBodies.Earth, new Vector3d(TestBodies.EarthRadius, 0, 0), 0);
            var engine = new EngineModuleDefinition(TestVehicles.Lv1BoosterThrust, TestVehicles.Lv1BoosterIspVac, TestVehicles.Lv1BoosterIspSl, 0.4,
                new[] { new PropellantRatio(TestParts.Lox, TestVehicles.Lv1Lox), new PropellantRatio(TestVehicles.Ch4, TestVehicles.Lv1Ch4) }, 0, 0, 0);
            double expected = TestVehicles.Lv1BoosterThrust * TestVehicles.Lv1BoosterIspSl / TestVehicles.Lv1BoosterIspVac;
            Assert.That(EnginePerformance.Thrust(engine, 1, pressure), Is.EqualTo(expected).Within(0.1).Percent);
        }
    }
}

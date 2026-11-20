using NUnit.Framework;
using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;
using Spatium.Gameplay.Vehicles;
using Spatium.Tests.EditMode.Core;

namespace Spatium.Tests.EditMode.Gameplay.Vehicles
{
    /// <summary>
    /// Smoke, sound and plumes read the real air: the density and pressure ratios against the US Standard Atmosphere 1976
    /// (NOAA-S/T 76-1562, geometric altitude: sea level ρ 1.2250 kg/m³, p 101 325 Pa; 11 km ρ 0.36480 kg/m³, p 22 700 Pa).
    /// </summary>
    public sealed class AtmosphereAirSourceTests
    {
        [Test]
        public void Air_fraction_is_the_density_ratio_of_the_standard_atmosphere()
        {
            BodyCatalog catalog = TestBodies.CreateCatalog();
            var air = new AtmosphereAirSource(catalog, new LayeredAtmosphereModel(catalog));
            double r = TestBodies.EarthRadius;

            Assert.That(air.AirFraction(TestBodies.Earth, r), Is.EqualTo(1f).Within(1e-6), "sea level");
            Assert.That(air.AirFraction(TestBodies.Earth, r + 11000), Is.EqualTo(0.36480 / 1.2250).Within(0.3).Percent, "11 km");
            Assert.That(air.PressureFraction(TestBodies.Earth, r + 11000), Is.EqualTo(22700.0 / 101325.0).Within(0.3).Percent, "11 km");
            Assert.That(air.AirFraction(TestBodies.Earth, r + 140000), Is.EqualTo(0f), "the top of the atmosphere is vacuum");
            Assert.That(air.AirFraction(TestBodies.Moon, TestBodies.MoonRadius), Is.EqualTo(0f), "airless");
            Assert.That(air.PressureFraction(TestBodies.Moon, TestBodies.MoonRadius), Is.EqualTo(0f), "airless");
        }

        [Test]
        public void Plumes_open_over_three_decades_of_pressure()
        {
            Assert.That(VehicleEnvironment.PlumeExpansionOf(1f, 3), Is.EqualTo(0f), "sea level: closed");
            Assert.That(VehicleEnvironment.PlumeExpansionOf(0.01f, 3), Is.EqualTo(2f / 3f).Within(1e-5), "two decades down");
            Assert.That(VehicleEnvironment.PlumeExpansionOf(1e-5f, 3), Is.EqualTo(1f), "beyond three decades: fully open");
            Assert.That(VehicleEnvironment.PlumeExpansionOf(0f, 3), Is.EqualTo(1f), "vacuum");
        }
    }
}

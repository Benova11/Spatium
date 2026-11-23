using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Thermal;

namespace Spatium.Tests.EditMode.Core.Thermal
{
    /// <summary>
    /// The radiative term (S5 T9, astrodynamics review A4): ½ × Tauber–Sutton (J. Spacecraft Rockets 28(1), 1991) for Earth air, against the
    /// correlation worked by hand from the paper's constants and f(V) table, and the convective term left as Sutton–Graves.
    /// </summary>
    public sealed class RadiativeHeatingTests
    {
        static StagnationHeating Heating() => new StagnationHeating(TestBodies.CreateCatalog(), ThermalSettings.Default);

        /// <summary>
        /// ρ 3.0e-4 kg/m³, V 10,625 m/s, R_n 3 m (near the nominal entry's heating pulse). By hand: f(V) = 81 + ½(115 − 81) = 98 (the table's
        /// 10,500 and 10,750 m/s rows); a = 1.072e6 · 10625^−1.88 · (3e-4)^−0.325 = 0.4033 (under the 0.5 cap for R_n 2–3 m);
        /// q = 4.736e4 · 3^0.4033 · (3e-4)^1.22 · 98 = 364.04 W/cm²; ½ of it 1.8202 MW/m².
        /// </summary>
        [Test]
        public void Half_the_Tauber_Sutton_flux_at_one_state()
        {
            StagnationFlux flux = Heating().At(TestBodies.Earth, 3.0e-4, 3.0, 10625.0);
            Assert.That(flux.Radiative, Is.EqualTo(1.8202e6).Within(0.001).Percent);
            Assert.That(flux.Convective, Is.EqualTo(SuttonGraves.EarthAir * System.Math.Sqrt(3.0e-4 / 3.0) * System.Math.Pow(10625.0, 3)).Within(1e-9).Percent,
                "the convective part stays Sutton–Graves");
            Assert.That(flux.Total, Is.EqualTo(flux.Convective + flux.Radiative));
        }

        /// <summary>
        /// The nose-radius cap: ρ 1e-5 kg/m³, V 9,500 m/s gives a = 1.503 by the formula, capped at 0.5 for a 3 m nose; f = 9.7;
        /// ½ · 4.736e4 · √3 · (1e-5)^1.22 · 9.7 = 0.31602 W/cm² = 3,160.2 W/m².
        /// </summary>
        [Test]
        public void The_nose_radius_exponent_is_capped()
        {
            Assert.That(Heating().At(TestBodies.Earth, 1e-5, 3.0, 9500.0).Radiative, Is.EqualTo(3160.2).Within(0.01).Percent);
        }

        /// <summary>Below the table (an orbital return at 7.8 km/s) there is no radiative term; an airless body heats not at all.</summary>
        [Test]
        public void No_radiative_term_below_nine_kilometres_a_second_or_without_air()
        {
            StagnationHeating heating = Heating();
            Assert.That(heating.At(TestBodies.Earth, 3.0e-4, 3.0, 7800.0).Radiative, Is.Zero);
            Assert.That(heating.Heats(TestBodies.Moon), Is.False);
            Assert.That(heating.At(TestBodies.Moon, 3.0e-4, 3.0, 10625.0).Total, Is.Zero);
        }
    }
}

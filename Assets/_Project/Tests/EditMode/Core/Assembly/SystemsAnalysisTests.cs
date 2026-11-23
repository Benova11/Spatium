using NUnit.Framework;
using Spatium.Core.Assembly;
using Spatium.Core.Comms;
using Spatium.Core.Power;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.AssemblyModel
{
    /// <summary>
    /// The hall's SYSTEMS section on the stock LV-9 for the lunar target (UX living-vehicle §8.1, against the M6 brief's numbers): 2 crew; wings
    /// 4.16 kW; cruise 1.6 kW; 10.5 kWh lasting 5.61 h alone; the LLO shadow 46.5 min draining 1.30 kWh (−12 %) and needing 2.76 kW; 68 % stowed to
    /// TLI (2 h); the capsule 45 % after recovery; O₂ 16.1, water 13.7, LiOH 14.1, food 12.2 d (water first); RCS S2 300, S3 150, R 400, capsule 60;
    /// omni + HGA, the Moon at LOW/HIGH; no checklist item (READY).
    /// </summary>
    public sealed class SystemsAnalysisTests
    {
        [Test]
        public void The_stock_LV9_meets_the_lunar_target_with_the_briefs_margins()
        {
            PartCatalog parts = TestLv9.Catalog();
            var analysis = new VehicleSystemsAnalysis(parts, TestBodies.CreateCatalog(), PowerSettings.Default, CommsSettings.Default);
            SystemsAnalysis a = analysis.Analyse(TestLv9.Lv9(parts), new MissionTargetDefinition("lunar", "lunar", null, false, MissionTargetCatalog.LunarTimeline));

            Assert.That(a.Crew, Is.EqualTo(2));
            Assert.That(a.WingsRated, Is.EqualTo(2 * 2082.33).Within(0.1), "brief §1: 4.16 kW");
            Assert.That(a.CruiseLoad, Is.EqualTo(1600), "brief §1: cruise 1.6 kW");
            Assert.That(a.BatteryAlone / 3600, Is.EqualTo(5.61).Within(0.01), "brief §8: 9.45 kWh × 0.95 / 1.6 kW");
            Assert.That(a.LongestShadow / 60, Is.EqualTo(46.47).Within(0.1), "brief §1: LLO 46.5 min");
            Assert.That(a.LongestShadowDrain / 3.6e6, Is.EqualTo(1.30).Within(0.01), "brief §1: 1.30 kWh per LLO eclipse");
            Assert.That(a.WorstOrbitGeneration / 1000, Is.EqualTo(2.76).Within(0.01), "brief §1: 2.76 kW to balance");
            // Brief §8 calc. 68 % at 2 h counts the 1.6 kW cruise; stowed, the antenna's 120 W (a Deployed load) is off: 1.48 kW → 70.3 % (≥ the brief's 65 %).
            Assert.That(a.LowestStowedToTli, Is.EqualTo(1 - 1480.0 * 7200 / 0.95 / (10.5 * 3.6e6)).Within(1e-9));
            Assert.That(a.LowestStowedToTli, Is.GreaterThanOrEqualTo(0.65), "brief §8: min ≥ 65 %");
            Assert.That(a.CapsuleAfterRecovery, Is.EqualTo(0.45).Within(0.01), "brief §8: calc. 45 % after 4 h of recovery");
            Assert.That(a.OxygenDays, Is.EqualTo(27 / (2 * 0.84)).Within(1e-9), "UX §8.1: O2 16.1 d");
            Assert.That(a.WaterDays, Is.EqualTo(82 / (2 * 3.0)).Within(1e-9), "13.7 d");
            Assert.That(a.LithiumHydroxideDays, Is.EqualTo(45.2 / (2 * 1.6)).Within(1e-9), "14.1 d");
            Assert.That(a.FoodDays, Is.EqualTo(44 / (2 * 1.8)).Within(1e-9), "12.2 d");
            Assert.That(a.FirstPool, Is.EqualTo(1), "water first");
            Assert.That(a.RcsHosts.ConvertAll(h => System.Math.Round(h.Kilograms, 6)), Is.EquivalentTo(new[] { 60.0, 400.0, 150.0, 300.0 }));
            Assert.That(a.Omnis, Is.EqualTo(2));
            Assert.That(a.Dishes, Is.EqualTo(1));
            Assert.That(a.FarthestTier, Is.EqualTo(LinkTier.High), "the HGA at the Moon");
            // Brief §1 surface row: load 1.8 kW; the booms along the Sun's azimuth at 11° give 4.16 × sin 11° = 0.79 kW, a deficit; across it 4.16 kW.
            Assert.That(a.SurfaceLoad, Is.EqualTo(1800));
            Assert.That(a.SurfaceWorstGeneration / 1000, Is.EqualTo(0.79).Within(0.01), "brief §1: 0.79 kW");
            Assert.That(a.SurfaceEnduranceWorstHeading, Is.EqualTo(0.9 * 37.8e6 * 0.95 / (1800 - a.SurfaceWorstGeneration)).Within(1e-6).Percent,
                "from full on the worst heading (≈ 8.9 h): longer than the 2 h stay, shorter than a day");
            Assert.That(a.Checks, Is.Empty, "READY");
        }
    }
}

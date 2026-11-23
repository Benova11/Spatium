using System.Text;
using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// LV-9's kick sweep 2.5–4.5° in 0.1° steps (flight-dynamics brief M5 finding 1 and §H row 1; category LongRun): each kick
    /// flies its program to the parking orbit and reports the orbit, the worst joint and when, the stage at orbit, the second
    /// stage's Δv left and the inclination. Acceptance: orbit at every kick 2.5–4.2°, and no joint above the design limit
    /// (failure / 1.4, 71 %) at any kick that reaches orbit. Before the attitude limits (S5 T2) 4.1–4.4° broke up at the hand-over
    /// and 3.4–4.0° flew over the design limit (up to 95 %); with them the kick is flown crisply and the window sits ≈ 0.5° lower:
    /// 4.3–4.5° now fly too flat to make orbit (reported, not asserted).
    /// </summary>
    [Category("LongRun")]
    public sealed class Lv9KickSweepTests
    {
        /// <summary>The design limit as a share of failure: the builders' sizing margin 1.4 (design §8).</summary>
        const double DesignLimit = 1.0 / 1.4;

        /// <summary>The ascent program's insertion tolerance on each apsis, m (flight-dynamics brief §A: 200 ± 5 km).</summary>
        const double InsertionTolerance = 5e3;

        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void LV9_kick_sweep_reaches_orbit_inside_the_design_limit()
        {
            var table = new StringBuilder();
            table.AppendLine("kick ° | orbit | peak joint % | governing | joint | at T+ s | stage | S2 Δv left m/s | i °");
            int missed = 0, over = 0;
            double lower = double.NaN, upper = double.NaN, secondStageUpper = double.NaN;
            for (int k = 25; k <= 45; k++)
            {
                double kick = 0.1 * k;
                PartCatalog catalog = TestLv9.Catalog();
                var mission = new AscentMission(TestLv9.Lv9(catalog), AscentMission.Lv9(30.0, kick, 35000.0, 1000.0, 100000.0), TestSimulation.Earth(catalog));
                bool reached = mission.FlyFrames(1500, 1.0 / 60.0, 4);
                StructurePeaks.Entry worst = null;
                foreach (StructurePeaks.Entry entry in mission.Structure.Entries)
                {
                    worst = worst == null || entry.Utilisation > worst.Utilisation ? entry : worst;
                }

                mission.Sim.Orbits.TryGet(mission.Vehicle.Id, out OrbitReadout orbit);
                table.AppendLine($"{kick,6:F1} | {(reached ? "yes" : "NO"),5} | {worst.Utilisation * 100,12:F1} | {worst.Governing,-11} | {worst.Parent + " → " + worst.Child,-45} | " +
                                 $"{worst.Time,7:F1} | {mission.Vehicle.CurrentStage,5} | {Lv9MissionTests.SecondStageDeltaV(mission.Sim, mission.Vehicle),14:F0} | " +
                                 $"{orbit.Orbit.Inclination * MathD.RadiansToDegrees:F3}");
                missed += reached || k > 42 ? 0 : 1;
                over += reached && worst.Utilisation > DesignLimit ? 1 : 0;
                bool inWindow = reached && worst.Utilisation <= DesignLimit && System.Math.Abs(orbit.Orbit.PeriapsisAltitude - 200e3) <= InsertionTolerance
                                && System.Math.Abs(orbit.Orbit.ApoapsisAltitude - 200e3) <= InsertionTolerance;
                lower = inWindow && double.IsNaN(lower) ? kick : lower;
                upper = inWindow && !double.IsNaN(lower) && (double.IsNaN(upper) || upper >= kick - 0.1 - 1e-9) ? kick : upper;
                secondStageUpper = inWindow && mission.Vehicle.CurrentStage <= 5 ? kick : secondStageUpper;
            }

            TestContext.WriteLine(table.ToString());
            TestContext.WriteLine($"window (orbit, ≤ 71 %, 200 ± 5 km): {lower:F1}–{upper:F1}°; on the second stage alone up to {secondStageUpper:F1}°");
            Assert.That(missed, Is.EqualTo(0), "orbit at every kick 2.5–4.2°");
            Assert.That(over, Is.EqualTo(0), "no joint over the design limit at any kick that reaches orbit");
            // The window's edges as the sweep finds them (S5 T9, review C9), against the brief's range: structurally sound and inserted
            // within the program's tolerance from 2.5° (or lower) to 4.2° (or higher), contiguous; the stock kick (3.2°) keeps the third
            // stage untouched.
            Assert.That(lower, Is.LessThanOrEqualTo(2.5 + 1e-9), "the window's lower edge at or below the brief's 2.5°");
            Assert.That(upper, Is.GreaterThanOrEqualTo(4.2 - 1e-9), "the window's upper edge at or above the brief's 4.2°");
            Assert.That(secondStageUpper, Is.GreaterThanOrEqualTo(3.2 - 1e-9), "the stock kick on the second stage alone");
        }
    }
}

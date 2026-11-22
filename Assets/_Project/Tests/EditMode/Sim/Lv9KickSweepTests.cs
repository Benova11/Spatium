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

        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void LV9_kick_sweep_reaches_orbit_inside_the_design_limit()
        {
            var table = new StringBuilder();
            table.AppendLine("kick ° | orbit | peak joint % | governing | joint | at T+ s | stage | S2 Δv left m/s | i °");
            int missed = 0, over = 0;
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
            }

            TestContext.WriteLine(table.ToString());
            Assert.That(missed, Is.EqualTo(0), "orbit at every kick 2.5–4.2°");
            Assert.That(over, Is.EqualTo(0), "no joint over the design limit at any kick that reaches orbit");
        }
    }
}

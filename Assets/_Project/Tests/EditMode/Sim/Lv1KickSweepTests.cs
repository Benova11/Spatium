using System.Text;
using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// LV-1's kick sweep 5–8° in 0.5° steps (flight-dynamics brief M5 finding 1, "check LV-1 the same way"; category LongRun):
    /// each kick flies LV-1's program and reports the orbit, the worst joint, the Δv expended, the angle of attack under load
    /// and the propellant left. Acceptance: orbit at every kick 5–7.5°, no joint failed, the angle of attack under 3° while
    /// q &gt; 5 kPa. 8° reached orbit before the attitude limits (S5 T2); flown crisply it is now too flat (reported).
    /// </summary>
    [Category("LongRun")]
    public sealed class Lv1KickSweepTests
    {
        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void LV1_kick_sweep_reaches_orbit_in_its_window()
        {
            var table = new StringBuilder();
            table.AppendLine("kick ° | orbit | peak joint % | joint | Δv m/s | AoA under load ° | propellant left t | i °");
            int missed = 0;
            for (int k = 10; k <= 16; k++)
            {
                double kick = 0.5 * k;
                var mission = new AscentMission(TestVehicles.Lv1(), AscentMission.Lv9(35.0, kick, 40000.0, 1000.0, 100000.0));
                bool reached = mission.FlyFrames(1500, 1.0 / 60.0, 4);
                StructurePeaks.Entry worst = null;
                foreach (StructurePeaks.Entry entry in mission.Structure.Entries)
                {
                    worst = worst == null || entry.Utilisation > worst.Utilisation ? entry : worst;
                }

                mission.Sim.Orbits.TryGet(mission.Vehicle.Id, out OrbitReadout orbit);
                table.AppendLine($"{kick,6:F1} | {(reached ? "yes" : "NO"),5} | {worst.Utilisation * 100,12:F1} | {worst.Parent + " → " + worst.Child,-40} | " +
                                 $"{mission.DeltaVExpended,6:F0} | {mission.MaxAngleOfAttackUnderLoad * MathD.RadiansToDegrees,16:F2} | {mission.PropellantLeft() / 1000,17:F2} | " +
                                 $"{orbit.Orbit.Inclination * MathD.RadiansToDegrees:F3}");
                missed += k > 15 || (reached && mission.MaxAngleOfAttackUnderLoad < 3 * MathD.DegreesToRadians && worst.Utilisation < 1) ? 0 : 1;
            }

            TestContext.WriteLine(table.ToString());
            Assert.That(missed, Is.EqualTo(0), "orbit at every kick 5–7.5°, joints intact, angle of attack under 3° above 5 kPa");
        }
    }
}

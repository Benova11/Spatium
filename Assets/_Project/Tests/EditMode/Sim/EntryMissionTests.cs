using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Terrain;
using Spatium.Tests.EditMode.Core;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The unguided entry of the as-built capsule from a lunar return (M5 brief §D–§G, acceptance §H): the physics end to end — trim
    /// from the centre-of-mass offset, the entry attitude mode at a constant bank, Sutton–Graves heating and ablation, the barometric
    /// parachute rule, splashdown — and its off-nominal cases. The guided program (a later task) is what the brief's guided numbers
    /// describe; here the constant-bank profile is flown and the differences reported.
    /// </summary>
    [Category("LongRun")]
    public sealed class EntryMissionTests
    {
        const double Deg = MathD.DegreesToRadians, G0 = PhysicalConstants.StandardGravity;

        static EntryMission Fly(double gamma, double bank, PartCatalog parts = null)
        {
            LongRunGate.RequireRequest();
            parts = parts ?? TestLv9.Catalog();
            TestSimulation sim = TestSimulation.Earth(parts);
            sim.LandSea.Register(TestBodies.Earth, Ocean());
            var mission = new EntryMission(sim, TestLv9.CapsuleStack(parts), 10_980, gamma * Deg, bank * Deg, -150 * Deg).Fly();
            TestContext.WriteLine(mission.Report());
            return mission;
        }

        /// <summary>A mask that is all water (the mission's splashdown is in the open Pacific).</summary>
        static LandSeaMask Ocean()
        {
            var bits = new byte[4 * 1];
            for (int i = 0; i < bits.Length; i++)
            {
                bits[i] = 0xFF;
            }

            return new LandSeaMask(8, 4, 67.5 * Deg, -157.5 * Deg, -45 * Deg, 45 * Deg, bits);
        }

        [Test]
        public void Explore()
        {
            Fly(-6.5, 65);
        }
    }
}

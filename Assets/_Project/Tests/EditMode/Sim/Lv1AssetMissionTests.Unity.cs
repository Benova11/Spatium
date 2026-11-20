using NUnit.Framework;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The shipping LV-1 — parts, blueprint and ascent program loaded from the assets — flown the way the game flies it:
    /// frames of 1/60 s through the coordinator at physics warp ×4, the program engaged once and run by Core every fixed
    /// step, ending on Core's completion rule. Same acceptance as the hand copy's mission (<see cref="MissionRunTests"/>).
    /// Category <c>LongRun</c>: inside Unity it runs only when <c>tools/sim/run-mission.sh</c> asks (see
    /// <see cref="LongRunGate"/>). Unity only.
    /// </summary>
    [Category("LongRun")]
    public sealed class Lv1AssetMissionTests
    {
        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void Shipping_LV1_flies_its_program_to_a_200_km_circular_orbit_at_physics_warp_4()
        {
            var mission = new AscentMission(ShippingLv1.Blueprint(), ShippingLv1.Program(), TestSimulation.Earth(ShippingLv1.Parts()));
            Assert.That(mission.FlyFrames(1500, 1.0 / 60.0, 4), Is.True, "orbit reached");
            MissionRunTests.Report(mission);
            MissionRunTests.AssertAscent(mission, new[] { "liftoff", "booster flame-out", "separation", "upper ignition", "separation" },
                TestVehicles.Lv1FirstBooster, TestVehicles.Lv1UpperEngine);
            Assert.That(mission.Vehicle.IndexOfPart(TestVehicles.Lv1Fairing), Is.EqualTo(-1), "fairing jettisoned");
            Assert.That(mission.Vehicle.IndexOfPart(TestVehicles.Lv1PayloadId), Is.GreaterThanOrEqualTo(0), "payload carried to orbit");
        }
    }
}

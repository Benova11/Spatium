using NUnit.Framework;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The shipping LV-9 — parts, blueprint and its asset's ascent program — flown the way the game flies it (frames of
    /// 1/60 s at physics warp ×4, the program run by Core every fixed step) to the 200 km parking orbit. Category
    /// <c>LongRun</c>: inside Unity it runs only when <c>tools/sim/run-mission.sh</c> asks. Unity only.
    /// </summary>
    [Category("LongRun")]
    public sealed class Lv9AssetMissionTests
    {
        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void Shipping_LV9_flies_its_program_to_a_200_km_parking_orbit_at_physics_warp_4()
        {
            var mission = new AscentMission(ShippingLv9.Blueprint(), ShippingLv9.Program(), TestSimulation.Earth(ShippingLv1.Parts()));
            bool reached = mission.FlyFrames(1500, 1.0 / 60.0, 4);
            MissionRunTests.Report(mission);
            TestContext.WriteLine(mission.Structure.Table());
            Assert.That(reached, Is.True, "orbit reached");
            mission.Sim.Orbits.TryGet(mission.Vehicle.Id, out OrbitReadout orbit);
            Assert.That(orbit.Orbit.ApoapsisAltitude, Is.EqualTo(AscentMission.TargetAltitude).Within(10000), "apoapsis 200 ± 10 km");
            Assert.That(orbit.Orbit.PeriapsisAltitude, Is.EqualTo(AscentMission.TargetAltitude).Within(10000), "periapsis 200 ± 10 km");
            Assert.That(mission.Structure.MaxUtilisation, Is.LessThan(1.0), "no joint failed");
            Assert.That(mission.Vehicle.IndexOfPart(TestLv9.Capsule1), Is.GreaterThanOrEqualTo(0), "spacecraft carried to orbit");
        }
    }
}

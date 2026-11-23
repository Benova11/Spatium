using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Vehicles
{
    /// <summary>Stage labels by role (UX return-and-entry §6.3, review B2): authored roles win; a design's default comes from its parts.</summary>
    public sealed class StageRolesTests
    {
        [Test]
        public void Authored_roles_name_the_stages()
        {
            TestSimulation sim = TestSimulation.Earth(TestLv9.Catalog());
            VehicleState lv9 = sim.Factory.Create(TestLv9.Lv9(TestLv9.Catalog()), new VehiclePlacement(TestBodies.Earth,
                new StateVector(new Vector3d(TestBodies.EarthRadius + 300e3, 0, 0), new Vector3d(0, 7700, 0)), QuaternionD.Identity, Vector3d.Zero, Situation.Flying));
            Assert.That(sim.Roles.RoleOf(lv9.Id, 8), Is.EqualTo("DESCENT"));
            Assert.That(sim.Roles.RoleOf(lv9.Id, 10), Is.EqualTo("RETURN"), "the return stage is not named after its engine (both are landers)");
            Assert.That(sim.Roles.RoleOf(lv9.Id, 6), Is.EqualTo("TLI"));
            // Gate S7 / UX gate leftover (S6 T6): the capsule's own last stage (its chutes) reads S13 CAPSULE, not CHUTES.
            Assert.That(StageLabels.Of(12, sim.Roles.RoleOf(lv9.Id, 12)), Is.EqualTo("S13 CAPSULE"));
        }

        [Test]
        public void A_designs_default_role_comes_from_its_parts_by_one_table()
        {
            // The lander stack carved from LV-9 has no authored roles: the descent stage carries the legs.
            TestSimulation sim = TestSimulation.Earth(TestLv9.Catalog());
            VehicleState stack = sim.Factory.Create(TestLv9.LanderStack(TestLv9.Catalog()), new VehiclePlacement(TestBodies.Earth,
                new StateVector(new Vector3d(TestBodies.EarthRadius + 300e3, 0, 0), new Vector3d(0, 7700, 0)), QuaternionD.Identity, Vector3d.Zero, Situation.Flying));
            Assert.That(sim.Roles.RoleOf(stack.Id, 0), Is.EqualTo(StageRoles.Descent));
            Assert.That(sim.Roles.RoleOf(stack.Id, 2), Is.EqualTo("ENGINE_LANDER"), "otherwise the engine's name");
        }
    }
}

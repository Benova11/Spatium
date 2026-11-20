using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Vehicles
{
    public sealed class MassPropertiesTests
    {
        const double Tolerance = 1e-9;

        // Hand calculation. A: 1000 kg, r 1, L 2 at z 0. B: 3000 kg, r 1.5, L 4 at z −3.
        // Solid cylinder about its axis ½ m r², across it m (3r² + L²)/12.
        // CoM z = (1000·0 + 3000·(−3)) / 4000 = −2.25; offsets: A +2.25, B −0.75.
        const double AAxial = 0.5 * 1000 * 1.0;                  // 500
        const double ATransverse = 1000 * (3 * 1.0 + 4.0) / 12;  // 583.33…
        const double BAxial = 0.5 * 3000 * 2.25;                 // 3375
        const double BTransverse = 3000 * (3 * 2.25 + 16.0) / 12; // 5687.5
        const double AShift = 1000 * 2.25 * 2.25;                // 5062.5
        const double BShift = 3000 * 0.75 * 0.75;                // 1687.5

        static MassProperties Compute(VehicleBlueprint blueprint)
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            return sim.Mass.Get(sim.SpawnFlying(blueprint));
        }

        [Test]
        public void Two_cylinder_stack_matches_the_hand_calculation()
        {
            MassProperties mp = Compute(TestParts.TwoCylinderStack());

            Assert.That(mp.Mass, Is.EqualTo(4000).Within(Tolerance));
            Assert.That(Vector3d.Distance(mp.CentreOfMass, new Vector3d(0, 0, -2.25)), Is.LessThan(Tolerance));
            Assert.That(mp.Inertia.M22, Is.EqualTo(AAxial + BAxial).Within(Tolerance), "axial");
            Assert.That(mp.Inertia.M00, Is.EqualTo(ATransverse + AShift + BTransverse + BShift).Within(Tolerance), "transverse X");
            Assert.That(mp.Inertia.M11, Is.EqualTo(ATransverse + AShift + BTransverse + BShift).Within(Tolerance), "transverse Y");
            Assert.That(System.Math.Abs(mp.Inertia.M01) + System.Math.Abs(mp.Inertia.M02) + System.Math.Abs(mp.Inertia.M12), Is.LessThan(Tolerance));
        }

        [Test]
        public void A_part_turned_on_its_side_swaps_its_axial_and_transverse_moments()
        {
            // Cylinder B rotated 90° about X: its axis now lies along Y.
            var blueprint = new VehicleBlueprint("Turned", new[]
            {
                TestParts.Root(0, "cyl-a"),
                new PartPlacement(1, "cyl-b", 0, "top", "bottom", new Vector3d(0, 0, -3), QuaternionD.AxisAngle(Vector3d.UnitX, System.Math.PI / 2)),
            }, new BlueprintStage[0]);

            MassProperties mp = Compute(blueprint);

            Assert.That(mp.Inertia.M00, Is.EqualTo(ATransverse + AShift + BTransverse + BShift).Within(Tolerance));
            Assert.That(mp.Inertia.M11, Is.EqualTo(ATransverse + AShift + BAxial + BShift).Within(Tolerance));
            Assert.That(mp.Inertia.M22, Is.EqualTo(AAxial + BTransverse).Within(Tolerance));
        }

        [Test]
        public void Propellant_is_a_point_mass_at_the_part_centre_and_drains_out_of_the_cache()
        {
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(TestParts.SingleStage());
            MassProperties full = sim.Mass.Get(vehicle);

            var tank = (TankModuleState)vehicle.Parts[vehicle.IndexOfPart(TestParts.TankS2)].Modules[0];
            tank.Amount -= 1000;
            vehicle.InvalidateMass();
            MassProperties drained = sim.Mass.Get(vehicle);

            // Removing a point mass m at z = −3 from the whole: M' = M − m, z' = (M z − m (−3)) / M'.
            Assert.That(drained.Mass, Is.EqualTo(full.Mass - 1000).Within(Tolerance));
            double expectedZ = (full.Mass * full.CentreOfMass.Z + 1000 * 3.0) / (full.Mass - 1000);
            Assert.That(drained.CentreOfMass.Z, Is.EqualTo(expectedZ).Within(Tolerance));
            // Axial moment: a point mass on the axis contributes nothing.
            Assert.That(drained.Inertia.M22, Is.EqualTo(full.Inertia.M22).Within(Tolerance));
        }
    }
}

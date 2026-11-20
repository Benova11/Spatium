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

        [TestCase(1.0)]
        [TestCase(0.5)]
        public void Settled_propellant_is_a_cylinder_filling_the_aft_part_of_the_tank(double fill)
        {
            // The upper tank alone: r 1, L 4, 500 kg dry, 3000 kg LOX/RP-1 when full. Propellant m_p = 3000 f fills the aft
            // fL: centroid z_p = −2 + 2f; dry centroid 0. Hand calculation about the common centre of mass.
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState vehicle = sim.SpawnFlying(new VehicleBlueprint("Tank", new[] { TestParts.Root(0, "tank-s2") }, new BlueprintStage[0]));
            var lox = (TankModuleState)vehicle.Parts[0].Modules[0];
            var rp1 = (TankModuleState)vehicle.Parts[0].Modules[1];
            lox.Amount = TestParts.TankS2Lox * fill;
            rp1.Amount = TestParts.TankS2Rp1 * fill;
            vehicle.InvalidateMass();
            MassProperties mp = sim.Mass.Get(vehicle);

            const double dry = TestParts.TankS2Dry, r = 1.0, length = 4.0;
            double mp_ = (TestParts.TankS2Lox + TestParts.TankS2Rp1) * fill;
            double zp = -0.5 * length + 0.5 * fill * length;
            double com = mp_ * zp / (dry + mp_);
            double transverse = dry * (3 * r * r + length * length) / 12 + dry * com * com
                                + mp_ * (3 * r * r + fill * length * fill * length) / 12 + mp_ * (zp - com) * (zp - com);
            double axial = 0.5 * (dry + mp_) * r * r;

            Assert.That(mp.Mass, Is.EqualTo(dry + mp_).Within(Tolerance));
            Assert.That(mp.CentreOfMass.Z, Is.EqualTo(com).Within(Tolerance));
            Assert.That(mp.Inertia.M00, Is.EqualTo(transverse).Within(Tolerance));
            Assert.That(mp.Inertia.M11, Is.EqualTo(transverse).Within(Tolerance));
            Assert.That(mp.Inertia.M22, Is.EqualTo(axial).Within(Tolerance));
            if (fill == 1.0)
            {
                // Full: one solid cylinder of the whole mass, centred.
                Assert.That(mp.Inertia.M00, Is.EqualTo(3500.0 * (3 + 16) / 12).Within(Tolerance));
            }
            else
            {
                // Half: CoM z = 1500·(−1)/2000 = −0.75.
                Assert.That(mp.CentreOfMass.Z, Is.EqualTo(-0.75).Within(Tolerance));
                Assert.That(mp.Inertia.M00, Is.EqualTo(500.0 * 19 / 12 + 500 * 0.5625 + 1500.0 * 7 / 12 + 1500 * 0.0625).Within(Tolerance));
            }
        }
    }
}

using NUnit.Framework;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Core.Vehicles;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The fast loop flies a hand copy of LV-9 (<see cref="TestLv9"/>); this catches it drifting from the shipping assets:
    /// same total mass, centre of mass and stage count; part by part the same dry mass, size, modules, aerodynamics and joint
    /// limits, and the nodes the copy places by; the shipping blueprint's parts meet node to node; and its stored program
    /// is the one the fast loop flies. Unity only.
    /// </summary>
    public sealed class Lv9AssetMirrorTests
    {
        [Test]
        public void The_hand_copy_of_LV9_agrees_with_the_shipping_assets()
        {
            PartCatalog copyParts = TestLv9.Catalog();
            TestSimulation mirror = Lv1AssetMirrorTests.FreeSpace(copyParts);
            TestSimulation shipping = Lv1AssetMirrorTests.FreeSpace(ShippingLv1.Parts());
            VehicleState copy = mirror.SpawnFlying(TestLv9.Lv9(copyParts));
            VehicleState real = shipping.SpawnFlying(ShippingLv9.Blueprint());

            MassProperties a = mirror.Mass.Get(copy), b = shipping.Mass.Get(real);
            TestContext.WriteLine($"copy {a.Mass:F1} kg, CoM z {a.CentreOfMass.Z:F3} m; assets {b.Mass:F1} kg, CoM z {b.CentreOfMass.Z:F3} m");
            Assert.That(a.Mass, Is.EqualTo(b.Mass).Within(1e-6).Percent, "total mass");
            Assert.That(copy.StageCount, Is.EqualTo(real.StageCount), "stage count");
            Assert.That(copy.AscentStageLimit, Is.EqualTo(real.AscentStageLimit), "payload marker");
            Assert.That(Vector3d.Distance(a.CentreOfMass, b.CentreOfMass), Is.LessThan(0.01), "centre of mass within 1 cm");

            foreach (PartDefinition expected in TestLv9.Definitions())
            {
                PartDefinition actual = shipping.Parts.Get(expected.Id);
                Assert.That(actual.DryMass, Is.EqualTo(expected.DryMass), expected.Id + " dry mass");
                Assert.That(actual.Radius, Is.EqualTo(expected.Radius).Within(0.001), expected.Id + " radius");
                Assert.That(actual.Length, Is.EqualTo(expected.Length).Within(0.001), expected.Id + " length");
                Assert.That(Vector3d.Distance(actual.CentreOfMassOffset, expected.CentreOfMassOffset), Is.LessThan(1e-9), expected.Id + " centre of mass");
                Assert.That(actual.Modules.Count, Is.EqualTo(expected.Modules.Count), expected.Id + " modules");
                for (int m = 0; m < expected.Modules.Count; m++)
                {
                    Lv1AssetMirrorTests.AssertModule(expected.Id, expected.Modules[m], actual.Modules[m]);
                }

                Assert.That(actual.Aero.IsStowed, Is.EqualTo(expected.Aero.IsStowed), expected.Id + " stowed");
                AssertTable(expected.Id + " top-face drag", expected.Aero.TopFaceDrag, actual.Aero.TopFaceDrag);
                AssertTable(expected.Id + " bottom-face drag", expected.Aero.BottomFaceDrag, actual.Aero.BottomFaceDrag);
                Assert.That(actual.Aero.NormalForce, Is.EqualTo(expected.Aero.NormalForce).Within(1e-12), expected.Id + " normal force");
                Assert.That(actual.Aero.TopNoseLength, Is.EqualTo(expected.Aero.TopNoseLength).Within(1e-4), expected.Id + " nose length");
                // Limits from the same design compression on the measured (float) size: 1e-3 %.
                Assert.That(actual.Structure.MaxCompression, Is.EqualTo(expected.Structure.MaxCompression).Within(1e-3).Percent, expected.Id + " compression limit");
                Assert.That(actual.Structure.MaxBending, Is.EqualTo(expected.Structure.MaxBending).Within(1e-3).Percent, expected.Id + " bending limit");
                Assert.That(actual.Structure.PressurePreload, Is.EqualTo(expected.Structure.PressurePreload).Within(1e-3).Percent, expected.Id + " preload");

                foreach (AttachNodeDefinition node in expected.AttachNodes)
                {
                    Assert.That(actual.TryGetAttachNode(node.Id, out AttachNodeDefinition shipped), Is.True, $"{expected.Id} node {node.Id}");
                    Assert.That(Vector3d.Distance(shipped.Position, node.Position), Is.LessThan(0.001), $"{expected.Id} node {node.Id} position");
                    Assert.That(Vector3d.Dot(shipped.Direction, node.Direction), Is.GreaterThan(0.999), $"{expected.Id} node {node.Id} direction");
                    Assert.That(shipped.Size, Is.EqualTo(node.Size).Within(0.001), $"{expected.Id} node {node.Id} diameter");
                }
            }

            // The program the fast loop flies is the asset's, as the game assembles it: all six vehicle values.
            AscentParameters flownProgram = AscentMission.Lv9Parameters, shippedProgram = ShippingLv9.Program();
            const double Exact = 1e-12;
            Assert.That(shippedProgram.PitchOverSpeed, Is.EqualTo(flownProgram.PitchOverSpeed).Within(Exact).Percent, "pitch-over speed");
            Assert.That(shippedProgram.PitchKick, Is.EqualTo(flownProgram.PitchKick).Within(Exact).Percent, "kick");
            Assert.That(shippedProgram.MaxAcceleration, Is.EqualTo(flownProgram.MaxAcceleration).Within(Exact).Percent, "max acceleration");
            Assert.That(shippedProgram.MaxDynamicPressure, Is.EqualTo(flownProgram.MaxDynamicPressure).Within(Exact).Percent, "q limit");
            Assert.That(shippedProgram.HandoverDynamicPressure, Is.EqualTo(flownProgram.HandoverDynamicPressure).Within(Exact).Percent, "handover q");
            Assert.That(shippedProgram.HandoverAltitude, Is.EqualTo(flownProgram.HandoverAltitude).Within(Exact).Percent, "handover altitude");
        }

        /// <summary>The shipping LV-9's parts meet node to node (the spacecraft's radial parts turned to their hard points).</summary>
        [Test]
        public void The_shipping_LV9_parts_meet_node_to_node()
        {
            BlueprintNodeTests.AssertNodesMeet(ShippingLv1.Parts(), ShippingLv9.Blueprint());
        }

        static void AssertTable(string what, MachTable expected, MachTable actual)
        {
            Assert.That(actual.Mach, Is.EqualTo(expected.Mach).AsCollection, what + " Mach points");
            for (int i = 0; i < expected.Values.Count; i++)
            {
                Assert.That(actual.Values[i], Is.EqualTo(expected.Values[i]).Within(1e-6), what + " value " + i);
            }
        }
    }
}

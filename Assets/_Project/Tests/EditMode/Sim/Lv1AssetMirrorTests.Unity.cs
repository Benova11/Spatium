using NUnit.Framework;
using Spatium.Core.Atmosphere;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The fast loop flies a hand copy of LV-1 (<see cref="TestVehicles.Lv1"/>); this catches the copy drifting from the
    /// shipping assets: same total mass, stage count and centre of mass, and part by part the same dry mass, propellant
    /// and engine figures. (Aerodynamic coefficients are not on the part assets yet: the shipping parts fly the
    /// <c>AeroCoefficients.Cylinder</c> default, the copy gives the fairing its ogive nose.) Unity only.
    /// </summary>
    public sealed class Lv1AssetMirrorTests
    {
        [Test]
        public void The_hand_copy_of_LV1_agrees_with_the_shipping_assets()
        {
            TestSimulation mirror = FreeSpace(null);
            TestSimulation shipping = FreeSpace(ShippingLv1.Parts());
            VehicleState copy = mirror.SpawnFlying(TestVehicles.Lv1());
            VehicleState real = shipping.SpawnFlying(ShippingLv1.Blueprint());

            MassProperties a = mirror.Mass.Get(copy), b = shipping.Mass.Get(real);
            TestContext.WriteLine($"copy {a.Mass:F1} kg, CoM z {a.CentreOfMass.Z:F3} m; assets {b.Mass:F1} kg, CoM z {b.CentreOfMass.Z:F3} m");
            Assert.That(a.Mass, Is.EqualTo(b.Mass).Within(1e-6).Percent, "total mass");
            Assert.That(copy.StageCount, Is.EqualTo(real.StageCount), "stage count");
            Assert.That(Vector3d.Distance(a.CentreOfMass, b.CentreOfMass), Is.LessThan(0.01), "centre of mass within 1 cm");

            foreach (PartDefinition expected in TestVehicles.Lv1Definitions())
            {
                PartDefinition actual = shipping.Parts.Get(expected.Id);
                Assert.That(actual.DryMass, Is.EqualTo(expected.DryMass), expected.Id + " dry mass");
                Assert.That(actual.Radius, Is.EqualTo(expected.Radius).Within(0.001), expected.Id + " radius");
                Assert.That(actual.Length, Is.EqualTo(expected.Length).Within(0.001), expected.Id + " length");
                Assert.That(actual.Modules.Count, Is.EqualTo(expected.Modules.Count), expected.Id + " modules");
                for (int m = 0; m < expected.Modules.Count; m++)
                {
                    AssertModule(expected.Id, expected.Modules[m], actual.Modules[m]);
                }

                // The nodes the copy places LV-1 by (the shipping part may carry more, e.g. radial nodes).
                foreach (AttachNodeDefinition node in expected.AttachNodes)
                {
                    Assert.That(actual.TryGetAttachNode(node.Id, out AttachNodeDefinition shipped), Is.True, $"{expected.Id} node {node.Id}");
                    Assert.That(Vector3d.Distance(shipped.Position, node.Position), Is.LessThan(0.001), $"{expected.Id} node {node.Id} position");
                    Assert.That(Vector3d.Dot(shipped.Direction, node.Direction), Is.GreaterThan(0.999), $"{expected.Id} node {node.Id} direction");
                }
            }
        }

        static void AssertModule(string part, IPartModuleDefinition expected, IPartModuleDefinition actual)
        {
            if (expected is TankModuleDefinition tank)
            {
                var other = (TankModuleDefinition)actual;
                Assert.That(other.Resource, Is.EqualTo(tank.Resource), part + " tank resource");
                Assert.That(other.Capacity, Is.EqualTo(tank.Capacity).Within(1e-6).Percent, part + " tank capacity");
            }
            else if (expected is EngineModuleDefinition engine)
            {
                var other = (EngineModuleDefinition)actual;
                Assert.That(other.VacuumThrust, Is.EqualTo(engine.VacuumThrust), part + " thrust");
                Assert.That(other.VacuumIsp, Is.EqualTo(engine.VacuumIsp), part + " Isp vac");
                Assert.That(other.SeaLevelIsp, Is.EqualTo(engine.SeaLevelIsp), part + " Isp sl");
                Assert.That(other.SpoolTime, Is.EqualTo(engine.SpoolTime), part + " spool");
                Assert.That(other.Propellants.Count, Is.EqualTo(engine.Propellants.Count), part + " propellants");
                for (int p = 0; p < engine.Propellants.Count; p++)
                {
                    Assert.That(other.Propellants[p].Resource, Is.EqualTo(engine.Propellants[p].Resource), part + " propellant");
                    Assert.That(other.Propellants[p].MassFraction, Is.EqualTo(engine.Propellants[p].MassFraction).Within(1e-9), part + " mixture");
                }
            }
            else
            {
                Assert.That(actual.GetType(), Is.EqualTo(expected.GetType()), part + " module kind");
            }
        }

        static TestSimulation FreeSpace(PartCatalog parts) =>
            new TestSimulation(new PointMassGravity(0), new VacuumAtmosphere(), new VacuumAmbient(), new NoTerrain(), parts);
    }
}

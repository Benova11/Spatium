using NUnit.Framework;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Aerodynamics
{
    /// <summary>
    /// A stowed appendage (<see cref="AeroCoefficients.Stowed"/>) is part of its host for the air: its deployed bounding
    /// cylinder (a solar wing's 6.7 m reach) neither shades the stack below it nor encloses its host, and it shows no face.
    /// </summary>
    public sealed class StowedShadowingTests
    {
        [Test]
        public void A_stowed_wing_shades_and_encloses_nothing()
        {
            var catalog = new PartCatalog(new[]
            {
                new PartDefinition("host", "Host", 1000, 1.0, 4.0, Vector3d.Zero, TestParts.StackNodes(2.0), null),
                new PartDefinition("base", "Wide base", 1000, 4.5, 4.0, Vector3d.Zero, TestParts.StackNodes(2.0), null),
                new PartDefinition("wing", "Wing", 40, 6.7, 1.0, Vector3d.Zero, null, null, AeroCoefficients.Stowed),
            });
            var blueprint = new VehicleBlueprint("V", new[]
            {
                TestParts.Root(1, "host"),
                TestParts.Below(2, "base", 1, -4.0),
                new PartPlacement(3, "wing", 1, "attach", "radial", new Vector3d(1.0, 0, 0.5), QuaternionD.Identity),
            }, new BlueprintStage[0]);
            VehicleState vehicle = new TestSimulation(new PointMassGravity(0), new Spatium.Core.Atmosphere.VacuumAtmosphere(), new Spatium.Core.Propulsion.VacuumAmbient(),
                new NoTerrain(), catalog).SpawnFlying(blueprint);
            var exposure = new PartExposure[3];

            new StackShadowing(catalog).Compute(vehicle, exposure);

            double baseAnnulus = System.Math.PI * (4.5 * 4.5 - 1.0 * 1.0);
            Assert.That(exposure[1].UpperArea, Is.EqualTo(baseAnnulus).Within(1e-9), "the base's annulus is open to the air (the wing does not shade it)");
            Assert.That(exposure[0].SideLength, Is.EqualTo(4.0).Within(1e-9), "the host's side is not enclosed by the wing");
            Assert.That(exposure[2].UpperArea + exposure[2].LowerArea, Is.EqualTo(0), "the wing shows no face");
        }
    }
}

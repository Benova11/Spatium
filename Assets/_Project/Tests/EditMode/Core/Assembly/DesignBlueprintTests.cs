using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Assembly;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.AssemblyModel
{
    /// <summary>Placements derived from node attachments, and the auto-staging rule, against the shipped LV-1.</summary>
    public sealed class DesignBlueprintTests
    {
        const double Millimetre = 1e-3;

        [Test]
        public void Lv1_PlacementsDerivedFromNodes_MatchTheShippedBlueprint()
        {
            var rig = new AssemblyRig();
            VehicleBlueprint shipped = TestVehicles.Lv1();

            VehicleDesign design = rig.Converter.FromBlueprint(shipped);
            VehicleBlueprint derived = rig.Converter.ToBlueprint(design);

            Assert.That(derived.Parts.Count, Is.EqualTo(shipped.Parts.Count));
            var byId = new Dictionary<int, PartPlacement>();
            foreach (PartPlacement p in derived.Parts)
            {
                byId[p.InstanceId] = p;
            }

            foreach (PartPlacement expected in shipped.Parts)
            {
                PartPlacement actual = byId[expected.InstanceId];
                Assert.That(Vector3d.Distance(actual.Position, expected.Position), Is.LessThan(Millimetre), expected.PartId);
                Assert.That(Vector3d.Angle(actual.Rotation.Rotate(Vector3d.UnitX), expected.Rotation.Rotate(Vector3d.UnitX)), Is.LessThan(1e-9), expected.PartId);
                Assert.That(Vector3d.Angle(actual.Rotation.Rotate(Vector3d.UnitZ), expected.Rotation.Rotate(Vector3d.UnitZ)), Is.LessThan(1e-9), expected.PartId);
                Assert.That(actual.ParentInstanceId, Is.EqualTo(expected.ParentInstanceId));
                Assert.That(actual.AttachNodeId, Is.EqualTo(expected.AttachNodeId));
                Assert.That(actual.ParentAttachNodeId, Is.EqualTo(expected.ParentAttachNodeId));
            }
        }

        [Test]
        public void Lv1_AutoStaging_ReproducesTheShippedStageList()
        {
            var rig = new AssemblyRig();
            VehicleBlueprint shipped = TestVehicles.Lv1();

            IReadOnlyList<DesignStage> auto = rig.AutoStaging.Build(rig.Converter.FromBlueprint(shipped));

            Assert.That(auto.Count, Is.EqualTo(shipped.Stages.Count));
            for (int s = 0; s < auto.Count; s++)
            {
                Assert.That(auto[s].PartInstanceIds, Is.EqualTo(shipped.Stages[s].PartInstanceIds), "stage " + s);
            }

            Assert.That(rig.Lv1().AutoStaging, Is.True, "a blueprint whose stages are the auto rule's opens with auto-staging on");
        }

        [Test]
        public void Lv1_HeightAndDiameter_FollowTheBoundingCylinders()
        {
            var rig = new AssemblyRig();
            DesignGeometry geometry = rig.Geometry.Derive(rig.Lv1());

            // Every LV-1 part stands upright: its cylinder spans z ± L/2 and reaches r + its offset from the axis.
            double top = double.MinValue, bottom = double.MaxValue, widest = 0;
            foreach (PartPlacement p in TestVehicles.Lv1().Parts)
            {
                PartDefinition definition = rig.Catalog.Get(p.PartId);
                top = System.Math.Max(top, p.Position.Z + 0.5 * definition.Length);
                bottom = System.Math.Min(bottom, p.Position.Z - 0.5 * definition.Length);
                widest = System.Math.Max(widest, System.Math.Sqrt(p.Position.X * p.Position.X + p.Position.Y * p.Position.Y) + definition.Radius);
            }

            Assert.That(geometry.TopZ, Is.EqualTo(top).Within(1e-9));
            Assert.That(geometry.DatumZ, Is.EqualTo(bottom).Within(1e-9));
            Assert.That(geometry.MaxDiameter, Is.EqualTo(2 * widest).Within(1e-9));
        }
    }
}

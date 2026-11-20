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

        /// <summary>
        /// LV-1's eight outer boosters fill one ring of the mount: opened as a design they form one symmetry group, as the
        /// editor's cluster fill makes them (the centre engine, alone on its ring, stays single). Deleting one deletes the
        /// eight; the blueprint written back is the shipped one (the placement test above holds with the groups present).
        /// </summary>
        [Test]
        public void Lv1_OuterBoosters_OpenAsOneSymmetryGroup()
        {
            var rig = new AssemblyRig();
            VehicleDesign design = rig.Converter.FromBlueprint(TestVehicles.Lv1());
            var outer = new List<int>();
            for (int id = TestVehicles.Lv1FirstBooster + 1; id < TestVehicles.Lv1FirstBooster + 9; id++)
            {
                outer.Add(id);
            }

            Assert.That(design.TryGetPart(TestVehicles.Lv1FirstBooster, out DesignPart centre) && centre.SymmetryGroup == 0, Is.True, "the centre engine");
            Assert.That(design.SymmetrySet(outer[0]), Is.EquivalentTo(outer));

            rig.Editor.Load(design);
            rig.Editor.DeletePart(outer[3], EditScope.SymmetrySet);
            Assert.That(rig.Editor.Design.ConnectedPartCount, Is.EqualTo(TestVehicles.Lv1().Parts.Count - 8));
            Assert.That(rig.Editor.Design.TryGetPart(TestVehicles.Lv1FirstBooster, out _), Is.True);
        }

        /// <summary>
        /// LV-9's repeated parts open in groups: the service module's two wings and four RCS quads, the lander's four legs, and
        /// each engine ring of the two mounts (S2: 4 + 3; S1: 4 + 12 + 18 = 34).
        /// </summary>
        [Test]
        public void Lv9_RepeatedParts_OpenInSymmetryGroups()
        {
            var rig = new AssemblyRig(TestLv9.Catalog());
            VehicleDesign design = rig.Converter.FromBlueprint(TestLv9.Lv9(TestLv9.Catalog()));
            var sizes = new Dictionary<string, List<int>>();
            var counted = new HashSet<int>();
            foreach (DesignPart part in design.Parts)
            {
                if (part.SymmetryGroup == 0 || !counted.Add(part.SymmetryGroup))
                {
                    continue;
                }

                if (!sizes.TryGetValue(part.PartId, out List<int> list))
                {
                    sizes[part.PartId] = list = new List<int>();
                }

                list.Add(design.SymmetrySet(part.InstanceId).Count);
            }

            Assert.That(sizes["solar_wing"], Is.EqualTo(new[] { 2 }));
            Assert.That(sizes["rcs_quad"], Is.EqualTo(new[] { 4 }));
            Assert.That(sizes["leg_lander"], Is.EqualTo(new[] { 4 }));
            Assert.That(sizes["engine_heavy"], Is.EquivalentTo(new[] { 4, 3, 4, 12, 18 }));
            Assert.That(rig.Converter.ToBlueprint(design).Parts.Count, Is.EqualTo(TestLv9.Lv9(TestLv9.Catalog()).Parts.Count));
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

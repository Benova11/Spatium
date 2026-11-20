using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Vehicles
{
    /// <summary>
    /// Placements meet: in LV-1 (the mirror of the shipping blueprint and part nodes; the shipping assets themselves in
    /// <c>Lv1AssetMirrorTests</c>), every part's attach node sits on its
    /// parent's attach node (within 1 cm) — the connection the structural model cuts and the
    /// separation pushes along is where the parts actually join.
    /// </summary>
    public sealed class BlueprintNodeTests
    {
        [Test]
        public void Every_LV1_placement_meets_its_parent_node_to_node()
        {
            AssertNodesMeet(new PartCatalog(TestVehicles.Lv1Definitions()), TestVehicles.Lv1());
        }

        /// <summary>Every placement's attach node sits on its parent's (within 1 cm); also run over the shipping LV-1 (Unity only).</summary>
        public static void AssertNodesMeet(PartCatalog catalog, VehicleBlueprint blueprint)
        {
            foreach (PartPlacement child in blueprint.Parts)
            {
                if (child.ParentInstanceId < 0)
                {
                    continue;
                }

                PartPlacement parent = Find(blueprint, child.ParentInstanceId);
                Assert.That(catalog.Get(child.PartId).TryGetAttachNode(child.AttachNodeId, out AttachNodeDefinition mine), Is.True, $"#{child.InstanceId} has node {child.AttachNodeId}");
                Assert.That(catalog.Get(parent.PartId).TryGetAttachNode(child.ParentAttachNodeId, out AttachNodeDefinition theirs), Is.True, $"#{parent.InstanceId} has node {child.ParentAttachNodeId}");

                Vector3d a = child.Position + child.Rotation.Rotate(mine.Position);
                Vector3d b = parent.Position + parent.Rotation.Rotate(theirs.Position);
                Assert.That(Vector3d.Distance(a, b), Is.LessThan(0.01), $"#{child.InstanceId} {child.PartId} meets #{parent.InstanceId} {parent.PartId}");
            }
        }

        static PartPlacement Find(VehicleBlueprint blueprint, int instanceId)
        {
            foreach (PartPlacement placement in blueprint.Parts)
            {
                if (placement.InstanceId == instanceId)
                {
                    return placement;
                }
            }

            throw new System.InvalidOperationException($"No placement #{instanceId}.");
        }
    }
}

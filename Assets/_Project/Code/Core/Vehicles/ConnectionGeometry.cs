using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Where a part's connection to its parent is and which way it points (pure functions; the one home for separation
    /// impulses and structural cuts). The point is the child's attach node — placements put it on the parent's node — and
    /// the axis is that node's direction reversed: a unit vector from the parent side into the child side (a fairing
    /// standing on its base ring points forward, a lower stage hanging from an interstage points aft). A child placed
    /// without a node (none named, or its definition lacks it) uses the midpoint of the two part origins and the line
    /// between them.
    /// </summary>
    public static class ConnectionGeometry
    {
        /// <summary>The connection between <paramref name="child"/> (of <paramref name="childDefinition"/>) and <paramref name="parent"/>, vehicle frame.</summary>
        public static void Of(PartState child, PartDefinition childDefinition, PartState parent, out Vector3d point, out Vector3d axis)
        {
            if (childDefinition.TryGetAttachNode(child.AttachNodeId, out AttachNodeDefinition node))
            {
                point = child.Position + child.Rotation.Rotate(node.Position);
                axis = -child.Rotation.Rotate(node.Direction);
                return;
            }

            point = (parent.Position + child.Position) * 0.5;
            axis = (child.Position - parent.Position).Normalized;
            if (axis.SqrMagnitude == 0)
            {
                axis = Vector3d.UnitZ;
            }
        }
    }
}

using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Structure
{
    /// <summary>
    /// Where a connection is and which way it points, from the child part's side (pure functions). The point is the
    /// child's attach node when that node faces the parent (it lies on the parent's side of the child's centre); otherwise
    /// the centre of the child's bounding-cylinder end face toward the parent — so a node id that names the wrong end
    /// (data that attaches a part by its far node) still gives the joint where the parts meet. The axis is a unit vector
    /// from the parent side into the child side (the node's direction reversed, or the child's axis away from that face).
    /// </summary>
    public static class ConnectionGeometry
    {
        /// <summary>The connection between <paramref name="child"/> (of <paramref name="childDefinition"/>) and <paramref name="parent"/>, vehicle frame.</summary>
        public static void Of(PartState child, PartDefinition childDefinition, PartState parent, out Vector3d point, out Vector3d axis)
        {
            Vector3d centre = child.Position;
            Vector3d toParent = parent.Position - centre;
            if (childDefinition.TryGetAttachNode(child.AttachNodeId, out AttachNodeDefinition node))
            {
                Vector3d nodePoint = centre + child.Rotation.Rotate(node.Position);
                if (Vector3d.Dot(nodePoint - centre, toParent) > 0)
                {
                    point = nodePoint;
                    axis = -child.Rotation.Rotate(node.Direction);
                    Orient(centre, point, ref axis);
                    return;
                }
            }

            Vector3d childAxis = child.Rotation.Rotate(Vector3d.UnitZ);
            double side = Vector3d.Dot(toParent, childAxis) >= 0 ? 1.0 : -1.0;
            point = centre + childAxis * (side * 0.5 * childDefinition.Length);
            axis = childAxis * -side;
        }

        /// <summary>Points the axis into the child (toward its centre) if the node's direction says otherwise.</summary>
        static void Orient(Vector3d centre, Vector3d point, ref Vector3d axis)
        {
            if (Vector3d.Dot(centre - point, axis) < 0)
            {
                axis = -axis;
            }
        }
    }
}

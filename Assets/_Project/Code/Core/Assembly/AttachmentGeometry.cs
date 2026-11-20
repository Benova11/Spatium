using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The attachment geometry's formulas (pure functions; the one home, used by <see cref="IDesignGeometry"/>, the blueprint
    /// converter and the editor's re-rooting). See <see cref="IDesignGeometry"/> for the rule.
    /// </summary>
    public static class AttachmentGeometry
    {
        /// <summary>
        /// How two nodes face: on a shared plane when both are stack nodes pointing the same way in their own frames (a
        /// fairing's bottom on the adapter's bottom), else end to end. A missing node faces end to end.
        /// </summary>
        public static NodeFacing Facing(NodeKindTable kinds, AttachNodeDefinition own, AttachNodeDefinition parent) =>
            own != null && parent != null && kinds.KindOf(own) == NodeKind.Stack && kinds.KindOf(parent) == NodeKind.Stack
            && Vector3d.Dot(own.Direction, parent.Direction) > 0.5
                ? NodeFacing.SharedPlane
                : NodeFacing.Opposed;

        /// <summary>
        /// The parent's node as attached to: position and direction in the parent's frame after the attachment's radial
        /// turn and shift (a missing node: the parent's origin, pointing along +Z).
        /// </summary>
        public static void ParentNode(PartDefinition parent, DesignAttachment attachment, out Vector3d position, out Vector3d direction, out bool found)
        {
            QuaternionD turn = QuaternionD.AxisAngle(Vector3d.UnitZ, attachment.RadialAngle);
            var shift = new Vector3d(0, 0, attachment.RadialHeight);
            found = parent.TryGetAttachNode(attachment.ParentNodeId, out AttachNodeDefinition node);
            position = (found ? turn.Rotate(node.Position) : Vector3d.Zero) + shift;
            direction = found ? turn.Rotate(node.Direction) : Vector3d.UnitZ;
        }

        /// <summary>
        /// Places <paramref name="child"/> hanging from <paramref name="parent"/> (at <paramref name="parentPosition"/>,
        /// <paramref name="parentRotation"/>) by <paramref name="attachment"/>: the part origin and part → frame rotation.
        /// </summary>
        public static void Place(Vector3d parentPosition, QuaternionD parentRotation, PartDefinition parent, PartDefinition child,
            DesignAttachment attachment, NodeKindTable kinds, double rollStep, out Vector3d position, out QuaternionD rotation)
        {
            ParentNode(parent, attachment, out Vector3d localPoint, out Vector3d localDirection, out bool parentFound);
            bool childFound = child.TryGetAttachNode(attachment.OwnNodeId, out AttachNodeDefinition own);
            parent.TryGetAttachNode(attachment.ParentNodeId, out AttachNodeDefinition parentNode);

            Vector3d point = parentPosition + parentRotation.Rotate(localPoint);
            Vector3d ownPoint = childFound ? own.Position : Vector3d.Zero;
            Vector3d ownDirection;
            Vector3d target;
            if (childFound && parentFound)
            {
                Vector3d direction = parentRotation.Rotate(localDirection);
                target = Facing(kinds, own, parentNode) == NodeFacing.SharedPlane ? direction : -direction;
                ownDirection = own.Direction;
            }
            else if (childFound)
            {
                // The parent's node is missing: keep the parent's orientation.
                ownDirection = own.Direction;
                target = parentRotation.Rotate(ownDirection);
            }
            else
            {
                // The part's node is missing: keep the parent's orientation.
                ownDirection = Vector3d.UnitZ;
                target = parentRotation.Rotate(Vector3d.UnitZ);
            }

            QuaternionD aligned = (QuaternionD.FromTo(parentRotation.Rotate(ownDirection), target) * parentRotation).Normalized;
            rotation = attachment.RollSteps == 0
                ? aligned
                : (QuaternionD.AxisAngle(target, attachment.RollSteps * rollStep) * aligned).Normalized;
            position = point - rotation.Rotate(ownPoint);
        }
    }
}

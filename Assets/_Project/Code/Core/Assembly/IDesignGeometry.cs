using Spatium.Core.Math;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Derives placements from node attachments — the one home of the attachment geometry. The rule: the parent's node
    /// (turned by the attachment's radial angle about, and shifted by its radial height along, the parent's +Z) gives a
    /// point A and a direction D in the vehicle frame; the part's node (point c, direction e in its own frame) is turned by
    /// the shortest rotation that makes it point along t = −D (end to end, <see cref="NodeFacing.Opposed"/>) or t = +D
    /// (<see cref="NodeFacing.SharedPlane"/>), starting from the parent's orientation, then rolled by the attachment's roll
    /// about t; the part origin is A − R·c. A node the part lacks (a missing-part placeholder) is taken at the part's origin.
    /// </summary>
    public interface IDesignGeometry
    {
        /// <summary>Every part's placement, every node, the extent (cached for the last design whose attachments are unchanged).</summary>
        DesignGeometry Derive(VehicleDesign design);

        /// <summary>
        /// Where a part <paramref name="partId"/> would sit attached by <paramref name="ownNodeId"/> at <paramref name="target"/>
        /// with <paramref name="rollSteps"/> (the ghost), in the frame of the target parent's tree.
        /// </summary>
        void PlaceGhost(VehicleDesign design, string partId, string ownNodeId, AttachTarget target, int rollSteps, out Vector3d position, out QuaternionD rotation);
    }
}

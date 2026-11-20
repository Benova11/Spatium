namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The compatibility rules (data-driven: <see cref="NodeKindTable"/>, <see cref="NodePairingTable"/>): node kinds pair,
    /// stack diameters match within tolerance, a node holds one attachment of each <see cref="NodeFacing"/>, and nothing
    /// hangs from itself. The editor refuses what this refuses; the ghost and the node overlay ask it too.
    /// </summary>
    public interface IAttachmentRules
    {
        /// <summary>
        /// Can a new part <paramref name="partId"/> attach by its node <paramref name="ownNodeId"/> at <paramref name="target"/>
        /// of <paramref name="design"/>?
        /// </summary>
        AttachCheck CheckPart(VehicleDesign design, string partId, string ownNodeId, AttachTarget target);

        /// <summary>
        /// Can the sub-assembly whose top is <paramref name="subAssemblyRoot"/> (loose or attached; it is lifted first) attach
        /// by that part's node <paramref name="ownNodeId"/> at <paramref name="target"/>? Adds the cycle check.
        /// </summary>
        AttachCheck CheckSubAssembly(VehicleDesign design, int subAssemblyRoot, string ownNodeId, AttachTarget target);

        /// <summary>
        /// The first node of <paramref name="partId"/> (in declaration order) that can attach at <paramref name="target"/>
        /// ("fits selection", and the snap's choice of node); false with the best refusal otherwise.
        /// </summary>
        bool TryFindOwnNode(VehicleDesign design, string partId, AttachTarget target, out string ownNodeId, out AttachCheck check);

        /// <summary>The kind of the node called <paramref name="nodeId"/>.</summary>
        NodeKind KindOf(string nodeId);
    }
}

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The verdict of <see cref="IAttachmentRules"/> on one candidate attachment, with the numbers the UI words it with
    /// (<c>2.5 m part on a 3.7 m node - needs an adapter (3.7 → 2.5 m)</c>).
    /// </summary>
    public readonly struct AttachCheck
    {
        public AttachCheck(AttachCompatibility compatibility, NodeKind ownKind, NodeKind parentKind, double ownDiameter, double parentDiameter, NodeFacing facing)
        {
            Compatibility = compatibility;
            OwnKind = ownKind;
            ParentKind = parentKind;
            OwnDiameter = ownDiameter;
            ParentDiameter = parentDiameter;
            Facing = facing;
        }

        public AttachCompatibility Compatibility { get; }
        public bool IsOk => Compatibility == AttachCompatibility.Ok;
        /// <summary>The attaching part's node kind.</summary>
        public NodeKind OwnKind { get; }
        /// <summary>The parent node's kind.</summary>
        public NodeKind ParentKind { get; }
        /// <summary>The attaching node's diameter, m (0 when the node declares none).</summary>
        public double OwnDiameter { get; }
        /// <summary>The parent node's diameter, m (0 when the node declares none).</summary>
        public double ParentDiameter { get; }
        /// <summary>How the two nodes would face.</summary>
        public NodeFacing Facing { get; }
    }
}

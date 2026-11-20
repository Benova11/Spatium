namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Where a part or sub-assembly is to attach: a parent instance's node, optionally turned about / shifted along the
    /// parent's +Z (a radial band position; see <see cref="DesignAttachment"/>).
    /// </summary>
    public readonly struct AttachTarget
    {
        public AttachTarget(int parentInstanceId, string parentNodeId, double radialAngle = 0, double radialHeight = 0)
        {
            ParentInstanceId = parentInstanceId;
            ParentNodeId = parentNodeId;
            RadialAngle = radialAngle;
            RadialHeight = radialHeight;
        }

        public int ParentInstanceId { get; }
        public string ParentNodeId { get; }
        /// <summary>Turn of the parent's node about the parent's +Z, rad.</summary>
        public double RadialAngle { get; }
        /// <summary>Shift of the parent's node along the parent's +Z, m.</summary>
        public double RadialHeight { get; }
    }
}

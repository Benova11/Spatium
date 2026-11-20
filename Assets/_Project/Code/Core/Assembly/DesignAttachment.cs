using System;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// How a design part hangs from its parent: node to node, never by position (positions are derived by
    /// <see cref="IDesignGeometry"/>). Immutable value. The parent's node may be turned by <see cref="RadialAngle"/> about
    /// the parent's own +Z axis and shifted by <see cref="RadialHeight"/> along it (symmetry copies around a part with
    /// fewer radial nodes than copies; a radial band's height snap). The part is then rolled by <see cref="RollSteps"/> ×
    /// <see cref="AssemblySettings.RollStep"/> about the attachment axis.
    /// </summary>
    public sealed class DesignAttachment : IEquatable<DesignAttachment>
    {
        /// <summary>Not attached: the root, or a loose sub-assembly's root on the floor.</summary>
        public static readonly DesignAttachment None = new DesignAttachment(-1, null, null, 0, 0, 0);

        public DesignAttachment(int parentInstanceId, string parentNodeId, string ownNodeId, int rollSteps, double radialAngle, double radialHeight)
        {
            ParentInstanceId = parentInstanceId;
            ParentNodeId = parentNodeId;
            OwnNodeId = ownNodeId;
            RollSteps = rollSteps;
            RadialAngle = radialAngle;
            RadialHeight = radialHeight;
        }

        /// <summary>The parent part's instance id; −1 when not attached.</summary>
        public int ParentInstanceId { get; }
        /// <summary>The parent's node this part attaches to (null when not attached).</summary>
        public string ParentNodeId { get; }
        /// <summary>This part's node that meets the parent's (null when not attached).</summary>
        public string OwnNodeId { get; }
        /// <summary>Roll about the attachment axis in steps of <see cref="AssemblySettings.RollStep"/> (any integer; wraps).</summary>
        public int RollSteps { get; }
        /// <summary>Turn of the parent's node about the parent's +Z axis, rad (0 = the node as declared).</summary>
        public double RadialAngle { get; }
        /// <summary>Shift of the parent's node along the parent's +Z axis, m (0 = the node as declared).</summary>
        public double RadialHeight { get; }
        /// <summary>True when the part hangs from a parent.</summary>
        public bool IsAttached => ParentInstanceId >= 0;

        /// <summary>The same attachment with another roll.</summary>
        public DesignAttachment WithRoll(int rollSteps) => new DesignAttachment(ParentInstanceId, ParentNodeId, OwnNodeId, rollSteps, RadialAngle, RadialHeight);

        /// <summary>The same nodes under another parent instance (used when a sub-assembly is copied).</summary>
        public DesignAttachment WithParent(int parentInstanceId) => new DesignAttachment(parentInstanceId, ParentNodeId, OwnNodeId, RollSteps, RadialAngle, RadialHeight);

        public bool Equals(DesignAttachment other) =>
            other != null && ParentInstanceId == other.ParentInstanceId && string.Equals(ParentNodeId, other.ParentNodeId, StringComparison.Ordinal)
            && string.Equals(OwnNodeId, other.OwnNodeId, StringComparison.Ordinal) && RollSteps == other.RollSteps
            && RadialAngle.Equals(other.RadialAngle) && RadialHeight.Equals(other.RadialHeight);

        public override bool Equals(object obj) => obj is DesignAttachment other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(ParentInstanceId, ParentNodeId, OwnNodeId, RollSteps, RadialAngle, RadialHeight);
    }
}

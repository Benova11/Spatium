using Spatium.Core.Math;

namespace Spatium.Core.Assembly
{
    /// <summary>One attach node of a placed part, for the node overlay (UX §7, <c>nodes[]</c>).</summary>
    public readonly struct DesignNode
    {
        public DesignNode(int instanceId, string nodeId, NodeKind kind, double diameter, Vector3d position, Vector3d direction,
            int opposedOccupant, int sharedPlaneOccupant, int ownAttachmentOf)
        {
            InstanceId = instanceId;
            NodeId = nodeId;
            Kind = kind;
            Diameter = diameter;
            Position = position;
            Direction = direction;
            OpposedOccupant = opposedOccupant;
            SharedPlaneOccupant = sharedPlaneOccupant;
            OwnAttachmentOf = ownAttachmentOf;
        }

        /// <summary>The part the node belongs to.</summary>
        public int InstanceId { get; }
        public string NodeId { get; }
        public NodeKind Kind { get; }
        /// <summary>Declared diameter, m (0 when none).</summary>
        public double Diameter { get; }
        /// <summary>Position, m, in the frame of <see cref="DerivedPlacement"/>.</summary>
        public Vector3d Position { get; }
        /// <summary>Unit direction out of the part.</summary>
        public Vector3d Direction { get; }
        /// <summary>The child attached end to end at this node as declared (no radial offset); −1 when free.</summary>
        public int OpposedOccupant { get; }
        /// <summary>The child attached on this node's plane; −1 when free.</summary>
        public int SharedPlaneOccupant { get; }
        /// <summary>The part's own parent link uses this node: the parent's instance id; −1 otherwise.</summary>
        public int OwnAttachmentOf { get; }
        /// <summary>True when nothing uses the node (no child of either facing, not the part's own link).</summary>
        public bool IsFree => OpposedOccupant < 0 && SharedPlaneOccupant < 0 && OwnAttachmentOf < 0;
    }
}

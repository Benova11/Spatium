using Spatium.Core.Math;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Where a design part sits, derived from its node attachments (never stored). Connected parts are in the vehicle frame
    /// (origin at the root part's origin, +Z up the stack — the blueprint's frame); a loose part is in its sub-assembly's
    /// frame (that sub-assembly's root at the origin, unrotated) — the floor position is presentation.
    /// </summary>
    public readonly struct DerivedPlacement
    {
        public DerivedPlacement(int instanceId, Vector3d position, QuaternionD rotation, int treeRoot, bool isConnected)
        {
            InstanceId = instanceId;
            Position = position;
            Rotation = rotation;
            TreeRoot = treeRoot;
            IsConnected = isConnected;
        }

        public int InstanceId { get; }
        /// <summary>Part origin, m (vehicle frame, or the loose sub-assembly's frame).</summary>
        public Vector3d Position { get; }
        /// <summary>Part → vehicle (or sub-assembly) rotation.</summary>
        public QuaternionD Rotation { get; }
        /// <summary>The instance id of the tree's top: the root, or the loose sub-assembly's root.</summary>
        public int TreeRoot { get; }
        /// <summary>True for parts of the vehicle (hanging from the root), false for loose parts.</summary>
        public bool IsConnected { get; }
    }
}

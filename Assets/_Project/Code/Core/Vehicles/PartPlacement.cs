using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>One part in a blueprint: which definition, where in the vehicle frame, and what it hangs from.</summary>
    public sealed class PartPlacement
    {
        public PartPlacement(
            int instanceId,
            string partId,
            int parentInstanceId,
            string attachNodeId,
            string parentAttachNodeId,
            Vector3d position,
            QuaternionD rotation,
            PartSettings settings = null)
        {
            InstanceId = instanceId;
            PartId = partId;
            ParentInstanceId = parentInstanceId;
            AttachNodeId = attachNodeId;
            ParentAttachNodeId = parentAttachNodeId;
            Position = position;
            Rotation = rotation;
            Settings = settings ?? PartSettings.Default;
        }

        /// <summary>Tank fills and thrust limit set in assembly (<see cref="PartSettings.Default"/>: full, unlimited).</summary>
        public PartSettings Settings { get; }

        /// <summary>Unique within the blueprint, ≥ 0.</summary>
        public int InstanceId { get; }

        public string PartId { get; }

        /// <summary>The parent's instance id; −1 for the root (exactly one).</summary>
        public int ParentInstanceId { get; }

        /// <summary>This part's node that attaches to the parent (null for the root).</summary>
        public string AttachNodeId { get; }

        /// <summary>The parent's node it attaches to (null for the root).</summary>
        public string ParentAttachNodeId { get; }

        /// <summary>Part origin in the vehicle frame, m.</summary>
        public Vector3d Position { get; }

        /// <summary>Part → vehicle rotation.</summary>
        public QuaternionD Rotation { get; }
    }
}

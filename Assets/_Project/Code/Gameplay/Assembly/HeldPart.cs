using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>One part of what is on the cursor, posed relative to the held top part (scene axes).</summary>
    public readonly struct HeldPart
    {
        public HeldPart(string partId, int instanceId, Vector3 localPosition, Quaternion localRotation)
        {
            PartId = partId;
            InstanceId = instanceId;
            LocalPosition = localPosition;
            LocalRotation = localRotation;
        }

        public string PartId { get; }

        /// <summary>The placed part this is (a lifted sub-assembly); −1 for a new part from the catalogue.</summary>
        public int InstanceId { get; }

        public Vector3 LocalPosition { get; }

        public Quaternion LocalRotation { get; }
    }
}

using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// One part's visual. Passive (rules §6): pose and engine output are set on it. The visual child is offset
    /// so that this transform sits at the part frame's origin (the centre of the bounding cylinder) while the
    /// art's pivot is the bottom attach plane.
    /// </summary>
    public sealed class PartView : MonoBehaviour
    {
        EnginePlumeView[] _plumes = System.Array.Empty<EnginePlumeView>();

        public string PartId { get; private set; }

        public int InstanceId { get; private set; }

        public void Bind(string partId, int instanceId)
        {
            PartId = partId;
            InstanceId = instanceId;
        }

        public void SetPlumes(EnginePlumeView[] plumes)
        {
            _plumes = plumes;
        }

        public void SetLocalPose(Vector3 position, Quaternion rotation)
        {
            transform.SetLocalPositionAndRotation(position, rotation);
        }

        public void SetEngineLevel(float level)
        {
            for (int i = 0; i < _plumes.Length; i++)
            {
                _plumes[i].SetLevel(level);
            }
        }
    }
}

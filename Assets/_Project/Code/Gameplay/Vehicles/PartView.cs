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
        PartMechanismView _mechanism;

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

        /// <summary>The part's moving pieces (legs), if its art has any; set once when the view is built.</summary>
        public void SetMechanism(PartMechanismView mechanism)
        {
            _mechanism = mechanism;
        }

        /// <summary>
        /// Poses the part's mechanism: 0 stowed, 1 deployed, and how far a leg's strut is compressed, m (no-op for a part without one).
        /// </summary>
        public void SetDeployment(float fraction, float compression)
        {
            if (_mechanism != null)
            {
                _mechanism.SetDeployment(fraction, compression);
            }
        }

        public void SetLocalPose(Vector3 position, Quaternion rotation)
        {
            transform.SetLocalPositionAndRotation(position, rotation);
        }

        /// <summary>The engine's plumes: thrust level 0..1 and how far they have opened with the thinning air, 0..1.</summary>
        public void SetEngineOutput(float level, float expansion)
        {
            for (int i = 0; i < _plumes.Length; i++)
            {
                _plumes[i].SetOutput(level, expansion);
            }
        }
    }
}

using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// One placed part in the hall: the part's art (the flight prefab, plumes off), a pick collider sized to its bounding
    /// cylinder, and an emissive tint for hover and selection. Passive (rules §6): the factory sets it up once, presenters
    /// set pose, tint and visibility. The transform sits at the part frame's origin, as in flight.
    /// </summary>
    public sealed class AssemblyPartView : MonoBehaviour
    {
        static readonly int EmissiveColorId = Shader.PropertyToID("_EmissiveColor");

        Renderer[] _renderers = System.Array.Empty<Renderer>();
        MaterialPropertyBlock _block;
        Collider _pick;
        Color _tint = Color.black;

        /// <summary>The part definition shown.</summary>
        public string PartId { get; private set; }

        /// <summary>The design instance shown; −1 while pooled.</summary>
        public int InstanceId { get; private set; } = -1;

        /// <summary>The pick collider's entity id (the picker maps raycast hits back to the view with it).</summary>
        public EntityId PickId => _pick.GetEntityId();

        /// <summary>Called once by the factory: the renderers that take the tint and the pick collider.</summary>
        public void Setup(Renderer[] renderers, Collider pick)
        {
            _renderers = renderers;
            _pick = pick;
            _block = new MaterialPropertyBlock();
        }

        public void Bind(string partId, int instanceId)
        {
            PartId = partId;
            InstanceId = instanceId;
        }

        public void SetLocalPose(Vector3 position, Quaternion rotation)
        {
            transform.SetLocalPositionAndRotation(position, rotation);
        }

        /// <summary>An emissive tint over the part (HDR nits); black clears it.</summary>
        public void SetTint(Color tint)
        {
            if (tint == _tint)
            {
                return;
            }

            _tint = tint;
            bool clear = tint.maxColorComponent <= 0f;
            _block.SetColor(EmissiveColorId, tint);
            for (int i = 0; i < _renderers.Length; i++)
            {
                // Cleared, the renderer goes back to its material alone (and the SRP batcher).
                _renderers[i].SetPropertyBlock(clear ? null : _block);
            }
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible)
            {
                gameObject.SetActive(visible);
            }
        }
    }
}

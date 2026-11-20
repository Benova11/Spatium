using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// One part of the ghost under the cursor (UX §4.1): the part's art with the translucent ghost material, or the caution
    /// one when the node under the cursor cannot take it. Passive: the factory sets it up once (the material arrays are made
    /// then, so switching state allocates nothing), presenters set pose and state.
    /// </summary>
    public sealed class GhostPartView : MonoBehaviour
    {
        Renderer[] _renderers = System.Array.Empty<Renderer>();
        Material[][] _ok = System.Array.Empty<Material[]>();
        Material[][] _incompatible = System.Array.Empty<Material[]>();
        bool _incompatibleShown;

        /// <summary>The part definition shown.</summary>
        public string PartId { get; private set; }

        /// <summary>Called once by the factory with each renderer's material arrays for both states.</summary>
        public void Setup(string partId, Renderer[] renderers, Material[][] ok, Material[][] incompatible)
        {
            PartId = partId;
            _renderers = renderers;
            _ok = ok;
            _incompatible = incompatible;
            for (int i = 0; i < _renderers.Length; i++)
            {
                _renderers[i].sharedMaterials = _ok[i];
            }
        }

        public void SetPose(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>The caution look (an incompatible node under the cursor) or the normal one.</summary>
        public void SetIncompatible(bool incompatible)
        {
            if (incompatible == _incompatibleShown)
            {
                return;
            }

            _incompatibleShown = incompatible;
            for (int i = 0; i < _renderers.Length; i++)
            {
                _renderers[i].sharedMaterials = incompatible ? _incompatible[i] : _ok[i];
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

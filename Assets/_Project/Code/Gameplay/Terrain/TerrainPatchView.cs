using UnityEngine;
using UnityEngine.Rendering;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>One terrain patch in the scene. Passive (rules §6): its mesh, material, pose and visibility are set on it.</summary>
    public sealed class TerrainPatchView : MonoBehaviour
    {
        [SerializeField] MeshFilter _filter;
        [SerializeField] MeshRenderer _renderer;

        /// <summary>The mesh this view draws (owned by the pool that made the view).</summary>
        public Mesh Mesh => _filter.sharedMesh;

        /// <summary>Wires the view's components and its mesh; called once by the pool that creates it.</summary>
        public void Bind(MeshFilter filter, MeshRenderer renderer, Mesh mesh)
        {
            _filter = filter;
            _renderer = renderer;
            _filter.sharedMesh = mesh;
        }

        public void SetMaterial(Material material)
        {
            if (_renderer.sharedMaterial != material)
            {
                _renderer.sharedMaterial = material;
            }
        }

        public void SetPose(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
        }

        public void SetCastsShadows(bool casts)
        {
            ShadowCastingMode mode = casts ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (_renderer.shadowCastingMode != mode)
            {
                _renderer.shadowCastingMode = mode;
            }
        }

        public void SetVisible(bool visible)
        {
            if (_renderer.enabled != visible)
            {
                _renderer.enabled = visible;
            }
        }
    }
}

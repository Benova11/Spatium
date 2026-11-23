using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// The exhaust column (S6 T10): the climbing vehicle's exhaust and condensation left in the air as one continuous, spreading column
    /// (Spatium/FX/ExhaustColumn: a camera-facing strip along its axis, each pixel integrating the column's Gaussian density across its
    /// view ray, sunlit by the light reaching its own altitude). Passive: its pose (a body-fixed frame at its first point), its points as a
    /// strip (two vertices per point: the axis point, its tangent, which side, when it formed, how wide and thick, how high) and the
    /// look's values this frame are set on it. One instance per session, under the vehicle root.
    /// </summary>
    public sealed class ExhaustColumnView : MonoBehaviour
    {
        static readonly int TimeId = Shader.PropertyToID("_ColumnTime");
        static readonly int WindLowId = Shader.PropertyToID("_WindLow");
        static readonly int WindJetId = Shader.PropertyToID("_WindJet");
        static readonly int WindHighId = Shader.PropertyToID("_WindHigh");
        static readonly int SpreadId = Shader.PropertyToID("_Spread");
        static readonly int ShapeId = Shader.PropertyToID("_ColumnShape");
        static readonly int SunTopId = Shader.PropertyToID("_SunTop");

        [SerializeField] MeshFilter _filter;
        [SerializeField] MeshRenderer _renderer;

        Mesh _mesh;
        MaterialPropertyBlock _block;

        public void SetPose(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
        }

        public void SetVisible(bool visible)
        {
            if (_renderer.enabled != visible)
            {
                _renderer.enabled = visible;
            }
        }

        /// <summary>The strip: <paramref name="vertexCount"/> vertices (axis points, tangents, uv0 = side, formed at, σ₀, thickness; uv1.x =
        /// altitude) and <paramref name="indexCount"/> triangle indices, in the column's own frame; <paramref name="bounds"/> holds it as it spreads.</summary>
        public void SetStrip(List<Vector3> points, List<Vector3> tangents, List<Vector4> shape, List<Vector4> altitude, List<int> indices, int vertexCount,
            int indexCount, Bounds bounds)
        {
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "Exhaust column" };
                _mesh.MarkDynamic();
                _mesh.indexFormat = IndexFormat.UInt32;
                _filter.sharedMesh = _mesh;
            }

            _mesh.Clear(true);
            _mesh.SetVertices(points, 0, vertexCount, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            _mesh.SetNormals(tangents, 0, vertexCount, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            _mesh.SetUVs(0, shape, 0, vertexCount, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            _mesh.SetUVs(1, altitude, 0, vertexCount, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            _mesh.SetIndices(indices, 0, indexCount, MeshTopology.Triangles, 0, false);
            _mesh.bounds = bounds;
        }

        /// <param name="time">Seconds since the column's first point (simulation time).</param>
        /// <param name="windLow">The wind at its knots in the column's frame (xyz, m/s) and the knot's altitude (w, m).</param>
        /// <param name="spread">σ's growth: a·√age + b·age, the first term × (1 + altitude / c).</param>
        /// <param name="shape">x the optical thickness scale, y the life (s), z the altitude it thins above (m), w that thinning's scale (m).</param>
        /// <param name="sunTop">The Sun above the air, rgb lux (linear), and the albedo in w.</param>
        public void SetLook(float time, Vector4 windLow, Vector4 windJet, Vector4 windHigh, Vector3 spread, Vector4 shape, Vector4 sunTop)
        {
            _block ??= new MaterialPropertyBlock();
            _block.SetFloat(TimeId, time);
            _block.SetVector(WindLowId, windLow);
            _block.SetVector(WindJetId, windJet);
            _block.SetVector(WindHighId, windHigh);
            _block.SetVector(SpreadId, spread);
            _block.SetVector(ShapeId, shape);
            _block.SetVector(SunTopId, sunTop);
            _renderer.SetPropertyBlock(_block);
        }

        void OnDestroy()
        {
            if (_mesh != null)
            {
                Destroy(_mesh);
            }
        }
    }
}

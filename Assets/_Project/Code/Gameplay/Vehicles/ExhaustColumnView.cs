using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>One vertex of the exhaust column's strip, laid out as the view's vertex stream.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ExhaustColumnVertex
    {
        /// <summary>The axis point, in the column's frame.</summary>
        public Vector3 Position;

        /// <summary>The axis tangent there (the shader turns the strip to the camera about it).</summary>
        public Vector3 Tangent;

        /// <summary>x which side (−1, +1), y when it formed (s after the column's first point), z σ₀, w the thickness.</summary>
        public Vector4 Shape;

        /// <summary>x the altitude it formed at, m.</summary>
        public Vector4 Height;
    }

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

        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

        // One interleaved stream, as ExhaustColumnVertex lays it out (the attributes the shader reads: position, normal = the axis tangent,
        // uv0 = side, formed at, σ₀, thickness; uv1.x = altitude).
        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4),
        };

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

        /// <summary>
        /// The whole strip (when a point is added): <paramref name="vertexCount"/> vertices and <paramref name="indexCount"/> triangle indices, in
        /// the column's own frame; <paramref name="bounds"/> holds it as it spreads. The mesh's buffers are sized once, to the arrays' lengths.
        /// </summary>
        public void SetStrip(ExhaustColumnVertex[] vertices, int vertexCount, int[] indices, int indexCount, Bounds bounds)
        {
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "Exhaust column" };
                _mesh.MarkDynamic();
                _mesh.SetVertexBufferParams(vertices.Length, Layout);
                _mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt32);
                _mesh.subMeshCount = 1;
                _filter.sharedMesh = _mesh;
            }

            _mesh.SetVertexBufferData(vertices, 0, 0, vertexCount, 0, Quiet);
            _mesh.SetIndexBufferData(indices, 0, 0, indexCount, Quiet);
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, indexCount) { firstVertex = 0, vertexCount = vertexCount, bounds = bounds }, Quiet);
            _mesh.bounds = bounds;
        }

        /// <summary>Rewrites <paramref name="count"/> vertices from <paramref name="first"/> (the live head moving with the nozzles); the triangles stay.</summary>
        public void SetStripVertices(ExhaustColumnVertex[] vertices, int first, int count, Bounds bounds)
        {
            if (_mesh == null)
            {
                return;
            }

            _mesh.SetVertexBufferData(vertices, first, first, count, 0, Quiet);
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

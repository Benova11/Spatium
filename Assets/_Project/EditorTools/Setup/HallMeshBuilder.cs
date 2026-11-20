using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spatium.EditorTools.Setup
{
    /// <summary>
    /// Accumulates simple solids (boxes, cylinders, rings, quads) into one mesh, so a whole hall structure in one material
    /// is one draw. UVs are in metres divided by <see cref="UvMetres"/> (world-scale texturing). Editor-only.
    /// </summary>
    sealed class HallMeshBuilder
    {
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Vector2> _uvs = new List<Vector2>();
        readonly List<int> _triangles = new List<int>();

        public HallMeshBuilder(float uvMetres = 1f)
        {
            UvMetres = uvMetres;
        }

        /// <summary>Metres per texture repeat.</summary>
        public float UvMetres { get; }

        public bool IsEmpty => _vertices.Count == 0;

        /// <summary>An axis-aligned box (before <paramref name="rotation"/>) of <paramref name="size"/> centred on <paramref name="centre"/>.</summary>
        public void Box(Vector3 centre, Vector3 size, Quaternion rotation)
        {
            Vector3 h = size * 0.5f;
            // +X, −X, +Y, −Y, +Z, −Z faces: normal, then the two in-face axes (u, v) with their half sizes.
            Face(centre, rotation, Vector3.right, Vector3.forward, Vector3.up, h.x, h.z, h.y);
            Face(centre, rotation, Vector3.left, Vector3.back, Vector3.up, h.x, h.z, h.y);
            Face(centre, rotation, Vector3.up, Vector3.right, Vector3.forward, h.y, h.x, h.z);
            Face(centre, rotation, Vector3.down, Vector3.right, Vector3.back, h.y, h.x, h.z);
            Face(centre, rotation, Vector3.forward, Vector3.left, Vector3.up, h.z, h.x, h.y);
            Face(centre, rotation, Vector3.back, Vector3.right, Vector3.up, h.z, h.x, h.y);
        }

        public void Box(Vector3 centre, Vector3 size) => Box(centre, size, Quaternion.identity);

        /// <summary>A box spanning from <paramref name="a"/> to <paramref name="b"/> with a square section of <paramref name="thickness"/>.</summary>
        public void Beam(Vector3 a, Vector3 b, float thickness)
        {
            Vector3 axis = b - a;
            float length = axis.magnitude;
            if (length < 1e-4f)
            {
                return;
            }

            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, axis / length);
            Box((a + b) * 0.5f, new Vector3(thickness, length, thickness), rotation);
        }

        /// <summary>An upright cylinder (with caps) standing on <paramref name="baseCentre"/>.</summary>
        public void Cylinder(Vector3 baseCentre, float radius, float height, int segments)
        {
            int start = _vertices.Count;
            float circumference = 2f * Mathf.PI * radius;
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * 2f * Mathf.PI / segments;
                var normal = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float u = circumference * i / segments / UvMetres;
                Add(baseCentre + normal * radius, normal, new Vector2(u, 0f));
                Add(baseCentre + normal * radius + Vector3.up * height, normal, new Vector2(u, height / UvMetres));
            }

            for (int i = 0; i < segments; i++)
            {
                int a = start + i * 2;
                _triangles.Add(a); _triangles.Add(a + 1); _triangles.Add(a + 3);
                _triangles.Add(a); _triangles.Add(a + 3); _triangles.Add(a + 2);
            }

            Disc(baseCentre + Vector3.up * height, 0f, radius, segments, true);
            Disc(baseCentre, 0f, radius, segments, false);
        }

        /// <summary>A flat ring (annulus) in the horizontal plane at <paramref name="centre"/>, facing up or down.</summary>
        public void Disc(Vector3 centre, float innerRadius, float outerRadius, int segments, bool up)
        {
            int start = _vertices.Count;
            Vector3 normal = up ? Vector3.up : Vector3.down;
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * 2f * Mathf.PI / segments;
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 inner = centre + radial * innerRadius, outer = centre + radial * outerRadius;
                Add(inner, normal, new Vector2(inner.x, inner.z) / UvMetres);
                Add(outer, normal, new Vector2(outer.x, outer.z) / UvMetres);
            }

            for (int i = 0; i < segments; i++)
            {
                int a = start + i * 2;
                if (up)
                {
                    _triangles.Add(a); _triangles.Add(a + 3); _triangles.Add(a + 1);
                    _triangles.Add(a); _triangles.Add(a + 2); _triangles.Add(a + 3);
                }
                else
                {
                    _triangles.Add(a); _triangles.Add(a + 1); _triangles.Add(a + 3);
                    _triangles.Add(a); _triangles.Add(a + 3); _triangles.Add(a + 2);
                }
            }
        }

        /// <summary>An upward-facing horizontal rectangle from (x0, z0) to (x1, z1) at height <paramref name="y"/>.</summary>
        public void FloorRect(float x0, float z0, float x1, float z1, float y)
        {
            int start = _vertices.Count;
            Add(new Vector3(x0, y, z0), Vector3.up, new Vector2(x0, z0) / UvMetres);
            Add(new Vector3(x0, y, z1), Vector3.up, new Vector2(x0, z1) / UvMetres);
            Add(new Vector3(x1, y, z1), Vector3.up, new Vector2(x1, z1) / UvMetres);
            Add(new Vector3(x1, y, z0), Vector3.up, new Vector2(x1, z0) / UvMetres);
            _triangles.Add(start); _triangles.Add(start + 1); _triangles.Add(start + 2);
            _triangles.Add(start); _triangles.Add(start + 2); _triangles.Add(start + 3);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = _vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        void Face(Vector3 centre, Quaternion rotation, Vector3 normal, Vector3 u, Vector3 v, float depth, float halfU, float halfV)
        {
            int start = _vertices.Count;
            Vector3 n = rotation * normal;
            Vector3 c = centre + n * depth;
            Vector3 du = rotation * u * halfU, dv = rotation * v * halfV;
            float su = halfU * 2f / UvMetres, sv = halfV * 2f / UvMetres;
            Add(c - du - dv, n, new Vector2(0f, 0f));
            Add(c - du + dv, n, new Vector2(0f, sv));
            Add(c + du + dv, n, new Vector2(su, sv));
            Add(c + du - dv, n, new Vector2(su, 0f));
            // Unity is left-handed: with u × v = −normal for these face tables, this winding faces outward.
            if (Vector3.Dot(Vector3.Cross(du, dv), n) < 0f)
            {
                _triangles.Add(start); _triangles.Add(start + 1); _triangles.Add(start + 2);
                _triangles.Add(start); _triangles.Add(start + 2); _triangles.Add(start + 3);
            }
            else
            {
                _triangles.Add(start); _triangles.Add(start + 2); _triangles.Add(start + 1);
                _triangles.Add(start); _triangles.Add(start + 3); _triangles.Add(start + 2);
            }
        }

        void Add(Vector3 position, Vector3 normal, Vector2 uv)
        {
            _vertices.Add(position);
            _normals.Add(normal);
            _uvs.Add(uv);
        }
    }
}

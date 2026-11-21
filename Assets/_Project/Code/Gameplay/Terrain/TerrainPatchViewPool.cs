using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Gameplay.Bodies;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Spatium.Gameplay.Terrain
{
    /// <inheritdoc cref="ITerrainPatchViews"/>
    /// <remarks>
    /// Views live under one root object made on first use. Each view owns one mesh, refilled from every patch it shows (the
    /// index list is the same for all patches and is written once per mesh). Disposal (the session scope's end) destroys the
    /// root, the views and every mesh made here. Materials are the bodies' assets, not copies.
    /// </remarks>
    public sealed class TerrainPatchViewPool : ITerrainPatchViews, IDisposable
    {
        readonly IBodyPresentationCatalog _bodies;
        readonly ushort[] _indices;
        readonly int _vertexCount;
        readonly Stack<TerrainPatchView> _free = new Stack<TerrainPatchView>();
        readonly List<Mesh> _meshes = new List<Mesh>();
        Transform _root;

        public TerrainPatchViewPool(IBodyPresentationCatalog bodies, TerrainSettings settings)
        {
            _bodies = bodies;
            TerrainMeshShape shape = settings.Shape;
            _indices = TerrainPatchIndices.Build(shape.Resolution);
            _vertexCount = shape.VertexCount;
        }

        public void Warm(int count)
        {
            while (_meshes.Count < count)
            {
                TerrainPatchView view = Create();
                view.SetVisible(false);
                _free.Push(view);
            }
        }

        public TerrainPatchView Acquire(BodyId body, TerrainPatchData patch)
        {
            TerrainPatchView view = _free.Count > 0 ? _free.Pop() : Create();
            Mesh mesh = view.Mesh;
            mesh.SetVertices(patch.Positions, 0, _vertexCount);
            mesh.SetNormals(patch.Normals, 0, _vertexCount);
            mesh.SetTangents(patch.Tangents, 0, _vertexCount);
            mesh.SetUVs(0, patch.Detail, 0, _vertexCount);
            mesh.SetUVs(1, patch.Map, 0, _vertexCount);
            mesh.SetColors(patch.Scales, 0, _vertexCount);
            if (mesh.GetIndexCount(0) == 0)
            {
                mesh.SetIndices(_indices, 0, _indices.Length, MeshTopology.Triangles, 0, false);
            }

            Vector3 centre = 0.5f * (patch.BoundsMin + patch.BoundsMax);
            mesh.bounds = new Bounds(centre, patch.BoundsMax - patch.BoundsMin);
            view.SetMaterial(_bodies.Get(body).SkyProfile.SurfaceMaterial);
            view.SetVisible(false);
            view.gameObject.SetActive(true);
            return view;
        }

        public void Release(TerrainPatchView view)
        {
            view.SetVisible(false);
            view.gameObject.SetActive(false);
            _free.Push(view);
        }

        public void Dispose()
        {
            for (int i = 0; i < _meshes.Count; i++)
            {
                Object.Destroy(_meshes[i]);
            }

            _meshes.Clear();
            _free.Clear();
            if (_root != null)
            {
                Object.Destroy(_root.gameObject);
                _root = null;
            }
        }

        TerrainPatchView Create()
        {
            if (_root == null)
            {
                _root = new GameObject("Terrain").transform;
            }

            var go = new GameObject("Terrain patch");
            go.transform.SetParent(_root, false);
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var mesh = new Mesh { name = "Terrain patch", indexFormat = IndexFormat.UInt16 };
            mesh.MarkDynamic();
            _meshes.Add(mesh);
            var view = go.AddComponent<TerrainPatchView>();
            view.Bind(filter, renderer, mesh);
            return view;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Spatium.Gameplay.Terrain
{
    /// <inheritdoc cref="IRockViews"/>
    /// <remarks>Renderers are made at session start (or on first use past that) under one root and reused; disposal destroys the root and with it every renderer.</remarks>
    public sealed class RockViewPool : IRockViews, IDisposable
    {
        readonly List<MeshFilter> _filters = new List<MeshFilter>();
        readonly List<MeshRenderer> _renderers = new List<MeshRenderer>();
        Transform _root;
        int _shown;

        public void Warm(int count)
        {
            while (_filters.Count < count)
            {
                Create();
            }
        }

        public void SetRoot(Vector3 position, Quaternion rotation)
        {
            if (_root == null)
            {
                _root = new GameObject("Rocks").transform;
            }

            _root.SetPositionAndRotation(position, rotation);
        }

        public void Show(int index, Mesh mesh, Material material, Vector3 localPosition, Quaternion localRotation, Vector3 scale)
        {
            while (_filters.Count <= index)
            {
                Create();
            }

            MeshFilter filter = _filters[index];
            MeshRenderer renderer = _renderers[index];
            if (filter.sharedMesh != mesh)
            {
                filter.sharedMesh = mesh;
            }

            if (renderer.sharedMaterial != material)
            {
                renderer.sharedMaterial = material;
            }

            filter.transform.SetLocalPositionAndRotation(localPosition, localRotation);
            filter.transform.localScale = scale;
            if (!renderer.enabled)
            {
                renderer.enabled = true;
            }

            _shown = Math.Max(_shown, index + 1);
        }

        public void HideFrom(int first)
        {
            for (int i = first; i < _shown; i++)
            {
                _renderers[i].enabled = false;
            }

            _shown = Math.Min(_shown, first);
        }

        public void Dispose()
        {
            if (_root != null)
            {
                Object.Destroy(_root.gameObject);
                _root = null;
            }

            _filters.Clear();
            _renderers.Clear();
        }

        void Create()
        {
            if (_root == null)
            {
                _root = new GameObject("Rocks").transform;
            }

            var go = new GameObject("Rock");
            go.transform.SetParent(_root, false);
            _filters.Add(go.AddComponent<MeshFilter>());
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.enabled = false;
            _renderers.Add(renderer);
        }
    }
}

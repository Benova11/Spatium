using System;
using System.Collections.Generic;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Vehicles;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// Builds the hall's views under the design root and pools them: placed parts per part id (with a pick collider from the
    /// bounding cylinder and their plumes off), ghosts per part id (the ghost materials swapped in once), node markers. A part
    /// with no art gets a plain cylinder of its bounding size. Disposed with the hall's scope: the pools are dropped (their
    /// objects go with the scene) and the one runtime material — the placeholder's — is destroyed.
    /// </summary>
    public sealed class AssemblyViewFactory : IAssemblyViewFactory, IPartPickIndex, IDisposable
    {
        readonly IPartVisualLibrary _visuals;
        readonly IPartCatalog _parts;
        readonly AssemblyPresentationSettings _settings;
        readonly Transform _root;
        readonly Dictionary<string, Stack<AssemblyPartView>> _partPool = new Dictionary<string, Stack<AssemblyPartView>>();
        readonly Dictionary<string, Stack<GhostPartView>> _ghostPool = new Dictionary<string, Stack<GhostPartView>>();
        readonly Stack<NodeMarkerView> _markerPool = new Stack<NodeMarkerView>();
        readonly Dictionary<int, AssemblyPartView> _byPick = new Dictionary<int, AssemblyPartView>();
        Material _placeholder;

        public AssemblyViewFactory(IPartVisualLibrary visuals, IPartCatalog parts, AssemblyPresentationSettings settings, VehicleRoot root)
        {
            _visuals = visuals;
            _parts = parts;
            _settings = settings;
            _root = root.transform;
        }

        public AssemblyPartView AcquirePart(string partId, int instanceId)
        {
            AssemblyPartView view = _partPool.TryGetValue(partId, out Stack<AssemblyPartView> stack) && stack.Count > 0 ? stack.Pop() : BuildPart(partId);
            view.Bind(partId, instanceId);
            view.SetTint(Color.black);
            view.SetVisible(true);
            _byPick[view.PickId] = view;
            return view;
        }

        public void ReleasePart(AssemblyPartView view)
        {
            _byPick.Remove(view.PickId);
            view.Bind(view.PartId, -1);
            view.SetVisible(false);
            Pool(_partPool, view.PartId).Push(view);
        }

        public GhostPartView AcquireGhost(string partId)
        {
            GhostPartView view = _ghostPool.TryGetValue(partId, out Stack<GhostPartView> stack) && stack.Count > 0 ? stack.Pop() : BuildGhost(partId);
            view.SetIncompatible(false);
            view.SetVisible(true);
            return view;
        }

        public void ReleaseGhost(GhostPartView view)
        {
            view.SetVisible(false);
            Pool(_ghostPool, view.PartId).Push(view);
        }

        public NodeMarkerView AcquireMarker()
        {
            NodeMarkerView view = _markerPool.Count > 0 ? _markerPool.Pop() : BuildMarker();
            view.SetVisible(true);
            return view;
        }

        public void ReleaseMarker(NodeMarkerView view)
        {
            view.SetVisible(false);
            _markerPool.Push(view);
        }

        public bool TryGetPart(int colliderInstanceId, out AssemblyPartView view) => _byPick.TryGetValue(colliderInstanceId, out view);

        public void Dispose()
        {
            _partPool.Clear();
            _ghostPool.Clear();
            _markerPool.Clear();
            _byPick.Clear();
            if (_placeholder != null)
            {
                Object.Destroy(_placeholder);
                _placeholder = null;
            }
        }

        static Stack<T> Pool<T>(Dictionary<string, Stack<T>> pools, string partId)
        {
            if (!pools.TryGetValue(partId, out Stack<T> stack))
            {
                stack = new Stack<T>();
                pools[partId] = stack;
            }

            return stack;
        }

        /// <summary>The part's bounding cylinder; a part the catalogue no longer has (a craft file's placeholder) gets a 1 m × 2 m one.</summary>
        (float radius, float length) Size(string partId) =>
            _parts.TryGet(partId, out PartDefinition definition) ? ((float)definition.Radius, (float)definition.Length) : (0.5f, 2f);

        AssemblyPartView BuildPart(string partId)
        {
            (float radius, float length) = Size(partId);
            var holder = new GameObject(partId);
            holder.transform.SetParent(_root, false);
            var view = holder.AddComponent<AssemblyPartView>();
            Transform visual = BuildVisual(holder.transform, partId, radius, length);

            var pick = new GameObject("Pick");
            pick.transform.SetParent(holder.transform, false);
            // Unity's cylinder mesh is 2 tall and 1 across, centred: scaled to the bounding cylinder about the part origin.
            pick.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
            var collider = pick.AddComponent<MeshCollider>();
            collider.sharedMesh = _settings.PickCylinderMesh;

            view.Setup(TintableRenderers(visual), collider);
            return view;
        }

        GhostPartView BuildGhost(string partId)
        {
            (float radius, float length) = Size(partId);
            var holder = new GameObject(partId + " (ghost)");
            holder.transform.SetParent(_root, false);
            var view = holder.AddComponent<GhostPartView>();
            Transform visual = BuildVisual(holder.transform, partId, radius, length);
            foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true))
            {
                Object.Destroy(collider);
            }

            Renderer[] renderers = TintableRenderers(visual);
            var ok = new Material[renderers.Length][];
            var incompatible = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++)
            {
                int slots = renderers[i].sharedMaterials.Length;
                ok[i] = Filled(slots, _settings.GhostMaterial);
                incompatible[i] = Filled(slots, _settings.GhostIncompatibleMaterial);
                renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            view.Setup(partId, renderers, ok, incompatible);
            return view;
        }

        NodeMarkerView BuildMarker()
        {
            var marker = new GameObject("Node marker");
            marker.transform.SetParent(_root, false);
            marker.AddComponent<MeshFilter>().sharedMesh = _settings.NodeMarkerMesh;
            var renderer = marker.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _settings.NodeMarkerMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var view = marker.AddComponent<NodeMarkerView>();
            view.Setup(renderer);
            return view;
        }

        static Material[] Filled(int count, Material material)
        {
            var materials = new Material[count];
            for (int i = 0; i < count; i++)
            {
                materials[i] = material;
            }

            return materials;
        }

        /// <summary>The part's art under <paramref name="holder"/>, offset so the holder sits at the part frame's origin; plumes off.</summary>
        Transform BuildVisual(Transform holder, string partId, float radius, float length)
        {
            Transform visual;
            float centreAbovePivot = length * 0.5f;
            if (_visuals.TryGet(partId, out GameObject prefab))
            {
                centreAbovePivot = _visuals.CentreAbovePivot(partId);
                GameObject instance = Object.Instantiate(prefab, holder);
                visual = instance.transform;
                if (instance.TryGetComponent(out PartVisual authored))
                {
                    for (int i = 0; i < authored.Plumes.Length; i++)
                    {
                        authored.Plumes[i].SetOutput(0f, 0f);
                    }
                }
            }
            else
            {
                visual = new GameObject("Placeholder").transform;
                visual.SetParent(holder, false);
                GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.Destroy(cylinder.GetComponent<Collider>());
                cylinder.GetComponent<Renderer>().sharedMaterial = PlaceholderMaterial();
                cylinder.transform.SetParent(visual, false);
                cylinder.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
                cylinder.transform.localPosition = new Vector3(0f, length * 0.5f, 0f);
            }

            visual.localPosition = new Vector3(0f, -centreAbovePivot, 0f);
            visual.localRotation = Quaternion.identity;
            return visual;
        }

        /// <summary>The art's renderers that take a tint or the ghost material: every one but the exhaust plumes'.</summary>
        static Renderer[] TintableRenderers(Transform visual)
        {
            Renderer[] all = visual.GetComponentsInChildren<Renderer>(true);
            var kept = new List<Renderer>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].GetComponentInParent<EnginePlumeView>(true) == null)
                {
                    kept.Add(all[i]);
                }
            }

            return kept.ToArray();
        }

        /// <summary>A plain grey HDRP material for parts whose art is missing (the built-in default is not an HDRP shader).</summary>
        Material PlaceholderMaterial()
        {
            if (_placeholder == null)
            {
                _placeholder = new Material(Shader.Find("HDRP/Lit")) { name = "Assembly part placeholder" };
                _placeholder.SetColor("_BaseColor", new Color(0.6f, 0.6f, 0.6f));
                _placeholder.SetFloat("_Smoothness", 0.35f);
            }

            return _placeholder;
        }
    }
}

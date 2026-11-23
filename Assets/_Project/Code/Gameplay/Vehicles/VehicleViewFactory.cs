using System.Collections.Generic;
using Spatium.Core.Vehicles;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// Builds vehicle views under one scene root and pools part views per part id. A part with no prefab gets
    /// a plain cylinder of its bounding size, so a missing asset is visible rather than fatal.
    /// </summary>
    public sealed class VehicleViewFactory : IVehicleViewFactory, System.IDisposable
    {
        readonly IPartVisualLibrary _visuals;
        readonly IEffectVisualLibrary _effects;
        readonly IPartCatalog _parts;
        readonly Transform _root;
        readonly Dictionary<string, Stack<PartView>> _pool = new Dictionary<string, Stack<PartView>>();
        readonly Stack<VehicleView> _vehiclePool = new Stack<VehicleView>();

        public VehicleViewFactory(IPartVisualLibrary visuals, IEffectVisualLibrary effects, IPartCatalog parts, VehicleRoot root)
        {
            _visuals = visuals;
            _effects = effects;
            _parts = parts;
            _root = root.transform;
        }

        public VehicleView CreateVehicle(string name)
        {
            VehicleView view;
            if (_vehiclePool.Count > 0)
            {
                view = _vehiclePool.Pop();
            }
            else
            {
                view = new GameObject().AddComponent<VehicleView>();
                view.SetTrail(Object.Instantiate(_effects.ExhaustTrail, _root));
                view.SetDust(Object.Instantiate(_effects.SurfaceDust, _root));
                view.SetEntry(Object.Instantiate(_effects.EntryEffects, _root));
                view.SetSplash(Object.Instantiate(_effects.Splash, _root));
            }

            view.Trail.gameObject.SetActive(true);
            view.Dust.gameObject.SetActive(true);
            view.Entry.gameObject.SetActive(true);
            view.Entry.Clear();
            view.Splash.gameObject.SetActive(true);
            view.name = name;
            view.transform.SetParent(_root, false);
            view.gameObject.SetActive(true);
            return view;
        }

        public PartView AcquirePart(string partId, int instanceId)
        {
            PartView view = _pool.TryGetValue(partId, out Stack<PartView> stack) && stack.Count > 0 ? stack.Pop() : Build(partId);
            view.Bind(partId, instanceId);
            view.SetEngineOutput(0f, 0f);
            view.SetDeployment(0f, 0f);
            view.SetExteriorVisible(true);
            view.SetGlow(Color.black);
            view.gameObject.SetActive(true);
            return view;
        }

        public void ReleaseParts(VehicleView vehicle)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartView part = vehicle.Parts[i];
                part.gameObject.SetActive(false);
                part.transform.SetParent(_root, false);
                if (!_pool.TryGetValue(part.PartId, out Stack<PartView> stack))
                {
                    stack = new Stack<PartView>();
                    _pool[part.PartId] = stack;
                }

                stack.Push(part);
            }

            vehicle.ClearParts();
        }

        public void Release(VehicleView vehicle)
        {
            ReleaseParts(vehicle);
            vehicle.Trail.SetEmission(Vector3.zero, Vector3.down, 0f);
            vehicle.Trail.SetGlow(Vector3.zero, 0f, Color.black);
            vehicle.Trail.Clear();
            vehicle.Trail.gameObject.SetActive(false);
            vehicle.Dust.Clear();
            vehicle.Dust.gameObject.SetActive(false);
            vehicle.Entry.Clear();
            vehicle.Entry.gameObject.SetActive(false);
            vehicle.Splash.Clear();
            vehicle.Splash.gameObject.SetActive(false);
            vehicle.gameObject.SetActive(false);
            _vehiclePool.Push(vehicle);
        }

        Material _placeholder;

        /// <summary>The views are scene objects and go with the scene; the placeholder material is ours to destroy.</summary>
        public void Dispose()
        {
            if (_placeholder != null)
            {
                Object.Destroy(_placeholder);
                _placeholder = null;
            }
        }

        /// <summary>A plain white HDRP material for parts whose art is missing (the built-in default is not an HDRP shader).</summary>
        Material PlaceholderMaterial()
        {
            if (_placeholder == null)
            {
                _placeholder = new Material(Shader.Find("HDRP/Lit")) { name = "Part placeholder" };
                _placeholder.SetColor("_BaseColor", new Color(0.82f, 0.82f, 0.8f));
                _placeholder.SetFloat("_Smoothness", 0.35f);
            }

            return _placeholder;
        }

        /// <summary>The art's shell renderers, without the plumes (their views drive their own renderers).</summary>
        static Renderer[] ExteriorRenderers(GameObject instance)
        {
            var shell = new List<Renderer>();
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.TryGetComponent(out EnginePlumeView _))
                {
                    shell.Add(renderer);
                }
            }

            return shell.ToArray();
        }

        PartView Build(string partId)
        {
            PartDefinition definition = _parts.Get(partId);
            var holder = new GameObject(partId);
            var view = holder.AddComponent<PartView>();
            Transform visual;
            // The part frame's origin is the bounding cylinder's centre; art and placeholder pivots sit below it.
            float centreAbovePivot = (float)definition.Length * 0.5f;
            if (_visuals.TryGet(partId, out GameObject prefab))
            {
                centreAbovePivot = _visuals.CentreAbovePivot(partId);
                GameObject instance = Object.Instantiate(prefab, holder.transform);
                visual = instance.transform;
                if (instance.TryGetComponent(out PartVisual authored))
                {
                    view.SetPlumes(authored.Plumes);
                }

                view.SetMechanism(instance.GetComponentInChildren<PartMechanismView>(true));
                view.SetVisual(visual, ExteriorRenderers(instance));
            }
            else
            {
                visual = new GameObject("Placeholder").transform;
                visual.SetParent(holder.transform, false);
                GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.Destroy(cylinder.GetComponent<Collider>());
                cylinder.GetComponent<Renderer>().sharedMaterial = PlaceholderMaterial();
                cylinder.transform.SetParent(visual, false);
                // Unity's cylinder is 2 units tall and 1 wide, centred: size it and lift its base to the pivot.
                cylinder.transform.localScale = new Vector3((float)definition.Radius * 2f, (float)definition.Length * 0.5f, (float)definition.Radius * 2f);
                cylinder.transform.localPosition = new Vector3(0f, (float)definition.Length * 0.5f, 0f);
            }

            visual.localPosition = new Vector3(0f, -centreAbovePivot, 0f);
            visual.localRotation = Quaternion.identity;
            return view;
        }
    }
}

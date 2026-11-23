using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Recovery;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;
using Spatium.Gameplay.Vehicles.Data;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// The parachutes in the world (UX return-and-entry §10; functional, not final look): for every drawn vehicle with parachute sets, one
    /// <see cref="ParachuteCanopyView"/> per set from the factory, posed each frame from Core's read-out — hidden while packed or cut,
    /// reefed (narrow, filling) or open by its drag area against fully open, torn as shreds — its canopies' size from the set's data
    /// (D₀; the projected diameter ≈ 0.7·D₀ open) at the riser length the effects data gives (× D₀), trailing down the airflow from the
    /// attach point on the part. Runs after <see cref="VehiclesPresenter"/> (it reads the part views it posed).
    /// </summary>
    public sealed class ParachutesPresenter : IFramePresenter
    {
        /// <summary>A canopy's projected diameter over its nominal diameter, open (Knacke: ≈ 0.7 for a ringsail / conical ribbon).</summary>
        const float ProjectedFraction = 0.7f;

        readonly IUniverseReader _universe;
        readonly IParachuteReadouts _chutes;
        readonly IVehicleViewReader _views;
        readonly IParachuteViewFactory _factory;
        readonly Spatium.Core.Aerodynamics.IFlightConditions _conditions;
        readonly VehicleEffectsAsset _effects;
        readonly Spatium.Gameplay.Sky.IFocusSunlight _sunlight;
        readonly ParachuteSetReadout[] _sets = new ParachuteSetReadout[8];
        readonly Dictionary<long, ParachuteCanopyView> _shown = new Dictionary<long, ParachuteCanopyView>();
        readonly HashSet<long> _seen = new HashSet<long>();
        readonly List<long> _stale = new List<long>();

        public ParachutesPresenter(IUniverseReader universe, IParachuteReadouts chutes, IVehicleViewReader views, IParachuteViewFactory factory,
            Spatium.Core.Aerodynamics.IFlightConditions conditions, VehicleEffectsAsset effects, Spatium.Gameplay.Sky.IFocusSunlight sunlight)
        {
            _sunlight = sunlight;
            _universe = universe;
            _chutes = chutes;
            _views = views;
            _factory = factory;
            _conditions = conditions;
            _effects = effects;
        }

        public void Present(float frameSeconds)
        {
            _seen.Clear();
            IReadOnlyList<IVehicleReader> vehicles = _universe.Vehicles;
            for (int v = 0; v < vehicles.Count; v++)
            {
                IVehicleReader vehicle = vehicles[v];
                if (vehicle.Situation == Situation.Destroyed)
                {
                    continue;
                }

                int count = _chutes.Read(vehicle.Id, _sets, out _);
                for (int k = 0; k < count && k < _sets.Length; k++)
                {
                    PoseSet(vehicle, k, in _sets[k]);
                }
            }

            ReleaseUnseen();
        }

        void PoseSet(IVehicleReader vehicle, int index, in ParachuteSetReadout set)
        {
            CanopyLook look = Look(in set);
            ParachuteSetShape shape = set.Shape;
            if (look == CanopyLook.Hidden || !_views.TryGetPart(vehicle.Id.Value, shape.PartInstanceId, out PartView part))
            {
                return;
            }

            long key = (long)vehicle.Id.Value * 16 + index;
            _seen.Add(key);
            if (!_shown.TryGetValue(key, out ParachuteCanopyView view))
            {
                view = _factory.Acquire();
                _shown[key] = view;
            }

            // The air-relative velocity: the one home of the air-data formulas (IFlightConditions).
            Vector3d air = _conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, vehicle.Attitude).AirVelocity;
            Vector3 trail = air.SqrMagnitude > 1e-6 ? SceneSpace.ToScene(-air.Normalized) : part.transform.up;
            Vector3 attach = part.transform.TransformPoint(SceneSpace.ToScene(shape.AttachPoint));
            float nominal = (float)shape.NominalDiameter;
            float lux = (float)_sunlight.Illuminance;
            view.SetSunlight(new Color(lux, 0.97f * lux, 0.92f * lux, 0f));
            view.SetPose(attach, trail, set.Canopies, nominal, Mathf.Clamp01((float)shape.Inflation), look);
        }

        /// <summary>The set's state as it looks.</summary>
        CanopyLook Look(in ParachuteSetReadout set)
        {
            switch (set.State)
            {
                case ParachuteCanopyState.Reefed: return CanopyLook.Reefed;
                case ParachuteCanopyState.Full: return set.FillTimeLeft > _effects.FillingTime && set.Shape.Inflation < _effects.FillingInflation ? CanopyLook.Reefed : CanopyLook.Open;
                case ParachuteCanopyState.Torn: return CanopyLook.Torn;
                default: return CanopyLook.Hidden;
            }
        }

        void ReleaseUnseen()
        {
            _stale.Clear();
            foreach (KeyValuePair<long, ParachuteCanopyView> pair in _shown)
            {
                if (!_seen.Contains(pair.Key))
                {
                    _stale.Add(pair.Key);
                }
            }

            for (int i = 0; i < _stale.Count; i++)
            {
                _factory.Release(_shown[_stale[i]]);
                _shown.Remove(_stale[i]);
            }
        }
    }

    /// <summary>The recovery views (rules §7): parachute sets from a pool, built from the effects library's prefab (the sea is the ocean's).</summary>
    public interface IParachuteViewFactory
    {
        ParachuteCanopyView Acquire();

        void Release(ParachuteCanopyView view);

    }

    /// <summary>The reference <see cref="IParachuteViewFactory"/>: instantiates the effects library's parachute prefab under the vehicle root, pooled.</summary>
    public sealed class ParachuteViewFactory : IParachuteViewFactory
    {
        readonly IEffectVisualLibrary _library;
        readonly VehicleRoot _root;
        readonly Stack<ParachuteCanopyView> _pool = new Stack<ParachuteCanopyView>();

        public ParachuteViewFactory(IEffectVisualLibrary library, VehicleRoot root)
        {
            _library = library;
            _root = root;
        }

        public ParachuteCanopyView Acquire()
        {
            ParachuteCanopyView view = _pool.Count > 0 ? _pool.Pop() : Object.Instantiate(_library.Parachute, _root.transform);
            view.gameObject.SetActive(true);
            return view;
        }


        public void Release(ParachuteCanopyView view)
        {
            view.SetPose(Vector3.zero, Vector3.up, 0, 1f, 1f, CanopyLook.Hidden);
            view.gameObject.SetActive(false);
            _pool.Push(view);
        }
    }
}

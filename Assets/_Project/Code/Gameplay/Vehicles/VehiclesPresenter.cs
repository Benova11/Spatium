using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// Shows every vehicle in the universe: one view per vehicle, rebuilt when its part set changes (staging,
    /// breakup), posed each frame from the interpolated simulation state through the floating origin.
    /// </summary>
    public sealed class VehiclesPresenter : IFramePresenter
    {
        /// <summary>Beyond this distance from the origin a vehicle is not drawn in local space, metres.</summary>
        const double LocalRange = 300000.0;

        readonly IUniverseReader _universe;
        readonly ISimulationCoordinator _coordinator;
        readonly IFloatingOrigin _origin;
        readonly IVehicleViewFactory _factory;
        readonly VehicleEnvironment _environment;
        readonly Dictionary<int, VehicleView> _views = new Dictionary<int, VehicleView>();
        readonly List<int> _stale = new List<int>();
        readonly HashSet<int> _seen = new HashSet<int>();

        public VehiclesPresenter(IUniverseReader universe, ISimulationCoordinator coordinator, IFloatingOrigin origin, IVehicleViewFactory factory, VehicleEnvironment environment)
        {
            _universe = universe;
            _coordinator = coordinator;
            _origin = origin;
            _factory = factory;
            _environment = environment;
        }

        public void Present(float frameSeconds)
        {
            double alpha = _coordinator.InterpolationAlpha;
            _seen.Clear();

            IReadOnlyList<IVehicleReader> vehicles = _universe.Vehicles;
            for (int i = 0; i < vehicles.Count; i++)
            {
                IVehicleReader vehicle = vehicles[i];
                if (vehicle.Situation == Situation.Destroyed)
                {
                    continue;
                }

                Vector3d position = Vector3d.Lerp(vehicle.PreviousReferencePosition, vehicle.ReferencePosition, alpha);
                Vector3d offset = _origin.OffsetTo(vehicle.ReferenceBody, position);
                if (offset.SqrMagnitude > LocalRange * LocalRange)
                {
                    continue;
                }

                int id = vehicle.Id.Value;
                _seen.Add(id);
                if (!_views.TryGetValue(id, out VehicleView view))
                {
                    view = _factory.CreateVehicle(vehicle.Name);
                    _views[id] = view;
                }

                if (!Matches(view, vehicle))
                {
                    Rebuild(view, vehicle);
                }

                QuaternionD attitude = QuaternionD.Slerp(vehicle.PreviousAttitude, vehicle.Attitude, alpha);
                Vector3 scenePosition = SceneSpace.ToScene(offset);
                Quaternion sceneRotation = SceneSpace.ToScene(attitude);
                view.SetPose(scenePosition, sceneRotation);
                UpdateEngines(view, vehicle, scenePosition, sceneRotation, position.Magnitude);
            }

            ReleaseUnseen();
        }

        static bool Matches(VehicleView view, IVehicleReader vehicle)
        {
            if (view.Parts.Count != vehicle.Parts.Count)
            {
                return false;
            }

            for (int i = 0; i < view.Parts.Count; i++)
            {
                if (view.Parts[i].InstanceId != vehicle.Parts[i].InstanceId)
                {
                    return false;
                }
            }

            return true;
        }

        void Rebuild(VehicleView view, IVehicleReader vehicle)
        {
            _factory.ReleaseParts(view);
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                IPartReader part = vehicle.Parts[i];
                PartView partView = _factory.AcquirePart(part.DefinitionId, part.InstanceId);
                view.Add(partView);
                partView.SetLocalPose(SceneSpace.ToScene(part.Position), SceneSpace.ToScene(part.Rotation));
            }
        }

        void UpdateEngines(VehicleView view, IVehicleReader vehicle, Vector3 scenePosition, Quaternion sceneRotation, double radius)
        {
            float totalLevel = 0f;
            Vector3 nozzles = Vector3.zero;
            int firing = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                IReadOnlyList<IPartModuleReader> modules = vehicle.Parts[i].Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is IEngineModuleReader engine)
                    {
                        float level = engine.Ignited && !engine.FlamedOut ? (float)engine.Throttle : 0f;
                        view.Parts[i].SetEngineLevel(level);
                        if (level > 0f)
                        {
                            totalLevel += level;
                            nozzles += SceneSpace.ToScene(vehicle.Parts[i].Position);
                            firing++;
                        }
                    }
                }
            }

            // Smoke only forms in air: it thins with altitude and is gone in space.
            Vector3 shift = _environment.OriginShift.ShiftThisFrame;
            if (shift != Vector3.zero)
            {
                view.Trail.Shift(shift);
            }

            float air = _environment.AirFraction(vehicle.ReferenceBody, radius);
            if (firing == 0 || air <= 0f)
            {
                view.Trail.SetEmission(scenePosition, 0f);
                return;
            }

            Vector3 nozzleCentre = scenePosition + sceneRotation * (nozzles / firing);
            view.Trail.SetEmission(nozzleCentre, Mathf.Clamp01(totalLevel / firing) * air);
        }

        void ReleaseUnseen()
        {
            _stale.Clear();
            foreach (KeyValuePair<int, VehicleView> pair in _views)
            {
                if (!_seen.Contains(pair.Key))
                {
                    _stale.Add(pair.Key);
                }
            }

            for (int i = 0; i < _stale.Count; i++)
            {
                _factory.Release(_views[_stale[i]]);
                _views.Remove(_stale[i]);
            }
        }
    }
}

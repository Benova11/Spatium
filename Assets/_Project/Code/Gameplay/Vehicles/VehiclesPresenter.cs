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
    public sealed class VehiclesPresenter : IFramePresenter, IVehicleViewReader, IVehicleViewLookup
    {
        readonly IUniverseReader _universe;
        readonly ISimulationCoordinator _coordinator;
        readonly IFloatingOrigin _origin;
        readonly IVehicleViewFactory _factory;
        readonly IVehicleEnvironment _environment;
        readonly IVehicleModuleQuery _modules;
        readonly ILegPoses _legs;
        readonly Dictionary<int, VehicleView> _views = new Dictionary<int, VehicleView>();
        readonly List<int> _stale = new List<int>();
        readonly HashSet<int> _seen = new HashSet<int>();

        public VehiclesPresenter(IUniverseReader universe, ISimulationCoordinator coordinator, IFloatingOrigin origin, IVehicleViewFactory factory,
            IVehicleEnvironment environment, IVehicleModuleQuery modules, ILegPoses legs)
        {
            _legs = legs;
            _modules = modules;
            _universe = universe;
            _coordinator = coordinator;
            _origin = origin;
            _factory = factory;
            _environment = environment;
        }

        public bool TryGetVehicle(int vehicleId, out VehicleView view) => _views.TryGetValue(vehicleId, out view) && _seen.Contains(vehicleId);

        public bool TryGetPart(int vehicleId, int partInstanceId, out PartView part)
        {
            if (_views.TryGetValue(vehicleId, out VehicleView view))
            {
                for (int i = 0; i < view.Parts.Count; i++)
                {
                    if (view.Parts[i].InstanceId == partInstanceId)
                    {
                        part = view.Parts[i];
                        return true;
                    }
                }
            }

            part = null;
            return false;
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
                if (offset.SqrMagnitude > _environment.LocalRange * _environment.LocalRange)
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
                UpdateLegs(view, vehicle);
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
            // The plumes open as the ambient pressure falls: narrow and long at sea level, broad and faint in vacuum.
            float expansion = _environment.PlumeExpansion(vehicle.ReferenceBody, radius);
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                float level = (float)_modules.EngineLevel(vehicle.Parts[i]);
                view.Parts[i].SetEngineOutput(level, expansion);
                if (level > 0f)
                {
                    totalLevel += level;
                    nozzles += SceneSpace.ToScene(vehicle.Parts[i].Position);
                    firing++;
                }
            }

            // Smoke only forms in air: it thins with the air density and is gone in space.
            Vector3 shift = _environment.OriginShift.ShiftThisFrame;
            if (shift != Vector3.zero)
            {
                view.Trail.Shift(shift);
                view.Dust.Shift(shift);
            }

            float air = _environment.AirFraction(vehicle.ReferenceBody, radius);
            UpdateDust(view, vehicle, firing, totalLevel, nozzles);
            if (firing == 0 || air <= 0f)
            {
                view.Trail.SetEmission(scenePosition, Vector3.down, 0f);
                return;
            }

            Vector3 nozzleCentre = scenePosition + sceneRotation * (nozzles / firing);
            view.Trail.SetEmission(nozzleCentre, sceneRotation * Vector3.down, Mathf.Clamp01(totalLevel / firing) * air);
        }

        /// <summary>Dust blown off airless ground under the firing engines (their mean nozzle), by engine level and height.</summary>
        void UpdateDust(VehicleView view, IVehicleReader vehicle, int firing, float totalLevel, Vector3 nozzlesScene)
        {
            if (firing == 0)
            {
                view.Dust.SetEmission(view.Dust.transform.position, Vector3.up, 0f, 0f, 0f);
                return;
            }

            double alpha = _coordinator.InterpolationAlpha;
            Vector3d reference = Vector3d.Lerp(vehicle.PreviousReferencePosition, vehicle.ReferencePosition, alpha);
            QuaternionD attitude = QuaternionD.Slerp(vehicle.PreviousAttitude, vehicle.Attitude, alpha);
            Vector3d nozzle = reference + attitude.Rotate(SceneSpace.ToCore(nozzlesScene / firing));
            if (!_environment.TryGetDustGround(vehicle.ReferenceBody, nozzle, _coordinator.RenderTime, out DustGround dust))
            {
                view.Dust.SetEmission(view.Dust.transform.position, Vector3.up, 0f, 0f, 0f);
                return;
            }

            view.Dust.SetEmission(_origin.ToScene(vehicle.ReferenceBody, dust.Ground), SceneSpace.ToScene(dust.Up), dust.Strength * Mathf.Clamp01(totalLevel / firing),
                dust.Gravity, dust.Sunlight);
        }

        /// <summary>Legs drawn as the gear and contact models have them: how far out, and how far each strut is compressed.</summary>
        void UpdateLegs(VehicleView view, IVehicleReader vehicle)
        {
            double time = _coordinator.RenderTime;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (_legs.TryGet(vehicle, vehicle.Parts[i], time, out float deployment, out float compression))
                {
                    view.Parts[i].SetDeployment(deployment, compression);
                }
            }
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

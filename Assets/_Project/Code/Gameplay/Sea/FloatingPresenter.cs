using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Vehicles;
using UnityEngine;

namespace Spatium.Gameplay.Sea
{
    /// <summary>
    /// A splashed vehicle rides the swell (presentation only: Core holds it apex-up at sea level and is not moved). Runs after the
    /// vehicles are posed: each splashed vehicle drawn is lowered by its draft (<see cref="OceanSettings.Draft"/>: Core seats its lowest
    /// point on the surface; afloat its shield is under water), lifted by the waves as a body of its size feels them (shorter waves
    /// averaged out) and tilted part of the way with the surface's slope — slow, small and true to the same waves the sea draws.
    /// </summary>
    public sealed class FloatingPresenter : IFramePresenter
    {
        readonly IUniverseReader _universe;
        readonly IVehicleViewLookup _views;
        readonly IOceanFrame _sea;
        readonly OceanWaves _waves;
        readonly OceanSettings _settings;
        readonly IPartCatalog _parts;
        readonly Dictionary<string, float> _radius = new Dictionary<string, float>();

        public FloatingPresenter(IUniverseReader universe, IVehicleViewLookup views, IOceanFrame sea, OceanWaves waves, OceanSettings settings,
            IPartCatalog parts)
        {
            _universe = universe;
            _views = views;
            _sea = sea;
            _waves = waves;
            _settings = settings;
            _parts = parts;
        }

        public void Present(float frameSeconds)
        {
            if (!_sea.Active)
            {
                return;
            }

            IReadOnlyList<IVehicleReader> vehicles = _universe.Vehicles;
            for (int i = 0; i < vehicles.Count; i++)
            {
                IVehicleReader vehicle = vehicles[i];
                if (vehicle.Situation != Situation.Splashed || !_views.TryGetVehicle(vehicle.Id.Value, out VehicleView view))
                {
                    continue;
                }

                float size = 2f * Radius(vehicle);
                _waves.Sample(_sea.PatternOf(view.Position), size, _settings.BobFilter, out float height, out Vector2 slope);
                Vector3 up = _sea.Up;
                Vector3 tilted = (up - _settings.TiltFollow * (slope.x * _sea.East + slope.y * _sea.North)).normalized;
                view.Float(up * (height - _settings.Draft), Quaternion.FromToRotation(up, tilted));
            }
        }

        float Radius(IVehicleReader vehicle)
        {
            float largest = 0.5f;
            IReadOnlyList<IPartReader> parts = vehicle.Parts;
            for (int i = 0; i < parts.Count; i++)
            {
                string id = parts[i].DefinitionId;
                if (!_radius.TryGetValue(id, out float radius))
                {
                    radius = (float)_parts.Get(id).Radius;
                    _radius[id] = radius;
                }

                largest = Mathf.Max(largest, radius);
            }

            return largest;
        }
    }
}

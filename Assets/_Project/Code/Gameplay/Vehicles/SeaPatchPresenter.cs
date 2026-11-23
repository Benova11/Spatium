using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;
using Spatium.Gameplay.Vehicles.Data;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// Lays the sea patch (<see cref="SeaPatchView"/>) at sea level under the active vehicle while it is low over water on the land/sea mask
    /// (the capsule under its mains and afloat after splashdown), through the floating origin; hidden otherwise. Built once from the effects
    /// library's prefab (the session's one instance).
    /// </summary>
    public sealed class SeaPatchPresenter : IFramePresenter
    {
        readonly IUniverseReader _universe;
        readonly IBodyFrames _frames;
        readonly ITerrainModel _terrain;
        readonly IFloatingOrigin _origin;
        readonly IParachuteViewFactory _factory;
        readonly VehicleEffectsAsset _effects;
        SeaPatchView _view;

        public SeaPatchPresenter(IUniverseReader universe, IBodyFrames frames, ITerrainModel terrain, IFloatingOrigin origin, IParachuteViewFactory factory,
            VehicleEffectsAsset effects)
        {
            _universe = universe;
            _frames = frames;
            _terrain = terrain;
            _origin = origin;
            _factory = factory;
            _effects = effects;
        }

        public void Present(float frameSeconds)
        {
            _view ??= _factory.SeaPatch();
            if (_view == null)
            {
                return;
            }

            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle) || vehicle.Situation == Situation.Destroyed)
            {
                _view.SetShown(false);
                return;
            }

            double time = _universe.Time;
            GeodeticCoordinate here = _frames.ToGeodetic(vehicle.ReferenceBody, vehicle.Position, time);
            // A hand above the datum: the terrain's own sea floor sits at it (no z-fight); the hull rides a little low.
            var sea = new GeodeticCoordinate(here.Latitude, here.Longitude, 0.3);
            bool shown = here.Altitude < _effects.SeaPatchBelow && _terrain.KindAt(vehicle.ReferenceBody, sea) == SurfaceKind.Water;
            _view.SetShown(shown);
            if (!shown)
            {
                return;
            }

            Vector3d surface = _frames.SurfacePosition(vehicle.ReferenceBody, sea, time);
            _view.SetPose(_origin.ToScene(vehicle.ReferenceBody, surface), SceneSpace.ToScene(surface.Normalized), _effects.SeaPatchRadius);
        }
    }
}

using System.Collections.Generic;
using Spatium.Core.Contact;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;
using Spatium.Gameplay.Vehicles;
using UnityEngine;

namespace Spatium.Gameplay.Sea
{
    /// <summary>
    /// Splashdowns (return UX §10.3): when a drawn vehicle's touchdown report says water, its splash plays where it met the sea, sized by
    /// the report's sink speed and the vehicle's mass against the reference splash (<see cref="OceanSettings"/>: the column's speed with
    /// √size, the counts with size) — and its foam ring then fades over the settings' life. The spray is as bright as the sunlight on
    /// the sea makes it. Everything afloat stays put on the turning sea (the origin's shifts). Reports already there when the session
    /// opens are not replayed.
    /// </summary>
    public sealed class SplashPresenter : IFramePresenter
    {
        readonly IUniverseReader _universe;
        readonly ITouchdownReader _touchdowns;
        readonly IVehicleViewReader _views;
        readonly IOceanFrame _sea;
        readonly OceanSettings _settings;
        readonly IOriginShift _shift;
        readonly Dictionary<int, double> _played = new Dictionary<int, double>();
        bool _primed;

        public SplashPresenter(IUniverseReader universe, ITouchdownReader touchdowns, IVehicleViewReader views, IOceanFrame sea, OceanSettings settings,
            IOriginShift shift)
        {
            _universe = universe;
            _touchdowns = touchdowns;
            _views = views;
            _sea = sea;
            _settings = settings;
            _shift = shift;
        }

        public void Present(float frameSeconds)
        {
            Vector3 shift = _shift.ShiftThisFrame;
            float radiance = _settings.FoamAlbedo * _sea.Sunlight / Mathf.PI;
            IReadOnlyList<IVehicleReader> vehicles = _universe.Vehicles;
            for (int i = 0; i < vehicles.Count; i++)
            {
                IVehicleReader vehicle = vehicles[i];
                if (!_views.TryGetVehicle(vehicle.Id.Value, out VehicleView view))
                {
                    continue;
                }

                if (shift != Vector3.zero)
                {
                    view.Splash.Shift(shift);
                }

                view.Splash.SetRadiance(radiance);
                if (!_touchdowns.TryGetLastTouchdown(vehicle.Id, out TouchdownReport report) || report.Surface != SurfaceKind.Water)
                {
                    continue;
                }

                int id = vehicle.Id.Value;
                if (_played.TryGetValue(id, out double played) && played == report.Time)
                {
                    continue;
                }

                _played[id] = report.Time;
                if (!_primed || !_sea.Active)
                {
                    continue;
                }

                float speed = (float)(report.SinkRate / _settings.SplashReferenceSpeed);
                float mass = Mathf.Pow((float)(vehicle.Mass / _settings.SplashReferenceMass), 1f / 3f);
                view.Splash.Play(_sea.SeaLevelUnder(view.Position), _sea.Up, speed * mass, _settings.FoamLife);
            }

            _primed = true;
        }
    }
}

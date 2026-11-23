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
        readonly IVehicleViewLookup _views;
        readonly IOceanFrame _sea;
        readonly OceanSettings _settings;
        readonly IOriginShift _shift;
        readonly ISeaViews _seaViews;
        readonly Dictionary<int, double> _played = new Dictionary<int, double>();
        bool _primed;
        // The latest splash's foam ring: where (scene; carried with the origin's shifts), when (simulation time), how big.
        Vector3 _foamCentre;
        double _foamTime = double.NaN;
        float _foamSize;

        public SplashPresenter(IUniverseReader universe, ITouchdownReader touchdowns, IVehicleViewLookup views, IOceanFrame sea, OceanSettings settings,
            IOriginShift shift, ISeaViews seaViews)
        {
            _seaViews = seaViews;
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
            _foamCentre += shift;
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
                _foamCentre = _sea.SeaLevelUnder(view.Position);
                _foamTime = report.Time;
                _foamSize = speed * mass;
                view.Splash.Play(_foamCentre, _sea.Up, _foamSize, _settings.FoamLife);
            }

            _primed = true;
            UpdateFoam();
        }

        /// <summary>The foam ring spreads (√age) and fades over the settings' life; drawn by the ocean shader, so lit like the sea.</summary>
        void UpdateFoam()
        {
            double age = _sea.Time - _foamTime;
            if (double.IsNaN(_foamTime) || !_sea.Active || age > 3.0 * _settings.FoamLife)
            {
                _seaViews.Ocean.SetFoam(Vector3.zero, 0f, 1f, 0f);
                return;
            }

            float a = Mathf.Max(0f, (float)age);
            float size = Mathf.Max(0.3f, _foamSize);
            _seaViews.Ocean.SetFoam(_foamCentre, size * (1.6f + 1.8f * Mathf.Sqrt(a)), size * (0.8f + 0.25f * Mathf.Sqrt(a)),
                Mathf.Exp(-a / Mathf.Max(1f, _settings.FoamLife)));
        }
    }
}

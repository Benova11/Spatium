using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Sites;
using Spatium.Services.Rendering;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// The plumes' light (Sprint 6 T2; after <see cref="VehiclesPresenter"/> has posed the views): each firing vehicle's plumes as one
    /// point source a little below its nozzles — its luminous intensity the firing engines' share of
    /// <see cref="LaunchLookSettings.PlumeCandelaPerEngine"/>, bright in thick air from sea-level engines, a small share in thin air —
    /// lighting the pad, the tower and the vehicle with moving shadows (the vehicle's trail view holds the light), and the brightest one
    /// lighting the smoke and steam (<see cref="IEffectLighting"/>). The active vehicle's core luminance is what the camera stops down for
    /// (<see cref="PlumeExposureBand"/>).
    /// </summary>
    public sealed class PlumeLightPresenter : IFramePresenter, IPlumeGlow
    {
        readonly IUniverseReader _universe;
        readonly IEngineReadout _engines;
        readonly IVehicleEnvironment _environment;
        readonly IVehicleViewLookup _views;
        readonly LaunchLookSettings _settings;
        readonly IEffectLighting _effects;

        public PlumeLightPresenter(IUniverseReader universe, IEngineReadout engines, IVehicleEnvironment environment, IVehicleViewLookup views,
            LaunchLookSettings settings, IEffectLighting effects)
        {
            _universe = universe;
            _engines = engines;
            _environment = environment;
            _views = views;
            _settings = settings;
            _effects = effects;
        }

        public double CoreLuminance { get; private set; }

        public float BrightestCandela { get; private set; }

        public Vector3 BrightestPosition { get; private set; }

        public void Present(float frameSeconds)
        {
            float brightest = 0f;
            Vector3 brightestAt = Vector3.zero;
            CoreLuminance = 0.0;
            IReadOnlyList<IVehicleReader> vehicles = _universe.Vehicles;
            for (int v = 0; v < vehicles.Count; v++)
            {
                IVehicleReader vehicle = vehicles[v];
                if (vehicle.Situation == Situation.Destroyed || !_views.TryGetVehicle(vehicle.Id.Value, out VehicleView view))
                {
                    continue;
                }

                double radius = vehicle.ReferencePosition.Magnitude;
                // Thick air: the sea-level engines' plumes burn bright (afterburning in air); thin air leaves a faint, broad glow.
                float thick = 1f - _environment.PlumeExpansion(vehicle.ReferenceBody, radius);
                float candela = 0f, seaLevelShare = 0f;
                Vector3 nozzles = Vector3.zero;
                int firing = 0;
                for (int i = 0; i < vehicle.Parts.Count && i < view.Parts.Count; i++)
                {
                    IPartReader part = vehicle.Parts[i];
                    float level = (float)_engines.Level(part);
                    if (level <= 0f)
                    {
                        continue;
                    }

                    float bright = _engines.IsSeaLevelEngine(part) ? Mathf.Lerp(_settings.VacuumPlumeShare, 1f, thick) : _settings.VacuumPlumeShare;
                    candela += _settings.PlumeCandelaPerEngine * level * bright;
                    seaLevelShare = Mathf.Max(seaLevelShare, level * bright);
                    nozzles += view.Parts[i].transform.position;
                    firing++;
                }

                if (firing == 0)
                {
                    view.Trail.SetGlow(view.Position, 0f, _settings.PlumeLightColour);
                    continue;
                }

                Vector3 down = view.transform.rotation * Vector3.down;
                Vector3 at = nozzles / firing + down * _settings.PlumeLightOffset;
                view.Trail.SetGlow(at, candela, _settings.PlumeLightColour);
                if (candela > brightest)
                {
                    brightest = candela;
                    brightestAt = at;
                }

                if (vehicle.Id.Value == _universe.ActiveVehicleId.Value && view.Position.magnitude < _settings.PlumeExposureRange)
                {
                    CoreLuminance = _settings.PlumeCoreLuminance * seaLevelShare;
                }
            }

            BrightestCandela = brightest;
            BrightestPosition = brightestAt;
            _effects.SetPlumeLight(brightestAt, brightest, _settings.PlumeLightColour);
        }
    }
}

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
    /// (from the engine walk <see cref="VehiclesPresenter"/> already made: <see cref="IVehicleExhaustReader"/>), lighting the pad, the tower and the vehicle with moving shadows (the vehicle's trail view holds the light), and the brightest one
    /// lighting the smoke and steam (<see cref="IEffectLighting"/>). The active vehicle's core luminance is what the camera stops down for
    /// (<see cref="PlumeExposureBand"/>).
    /// </summary>
    public sealed class PlumeLightPresenter : IFramePresenter, IPlumeGlow
    {
        readonly IUniverseReader _universe;
        readonly IVehicleExhaustReader _exhaust;
        readonly IVehicleEnvironment _environment;
        readonly IVehicleViewLookup _views;
        readonly LaunchLookSettings _settings;
        readonly IEffectLighting _effects;

        public PlumeLightPresenter(IUniverseReader universe, IVehicleExhaustReader exhaust, IVehicleEnvironment environment, IVehicleViewLookup views,
            LaunchLookSettings settings, IEffectLighting effects)
        {
            _universe = universe;
            _exhaust = exhaust;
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
                if (vehicle.Situation == Situation.Destroyed || !_views.TryGetVehicle(vehicle.Id.Value, out VehicleView view)
                    || !_exhaust.TryGetExhaust(vehicle.Id.Value, out VehicleExhaust exhaust))
                {
                    continue;
                }

                if (exhaust.Firing == 0)
                {
                    view.Trail.SetGlow(view.Position, 0f, _settings.PlumeLightColour);
                    continue;
                }

                // Thick air: the sea-level engines' plumes burn bright (afterburning in air); thin air leaves a faint, broad glow.
                double radius = vehicle.ReferencePosition.Magnitude;
                float thick = 1f - _environment.PlumeExpansion(vehicle.ReferenceBody, radius);
                float seaLevelBright = Mathf.Lerp(_settings.VacuumPlumeShare, 1f, thick);
                float candela = _settings.PlumeCandelaPerEngine * (exhaust.SeaLevelSum * seaLevelBright + exhaust.VacuumSum * _settings.VacuumPlumeShare);
                float seaLevelShare = Mathf.Max(exhaust.SeaLevelPeak * seaLevelBright, exhaust.VacuumPeak * _settings.VacuumPlumeShare);

                Vector3 at = exhaust.NozzleCentre + exhaust.Direction * _settings.PlumeLightOffset;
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

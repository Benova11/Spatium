using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Vehicles;
using Spatium.Services.Rendering;
using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// The deluge's steam at ignition (Sprint 6 T2): while a vehicle's engines fire over the pad, the flame trench drives a cloud out of
    /// its mouth and steam boils up round the mount — fed in proportion to the engines' level, falling off as the nozzles climb
    /// (<see cref="LaunchLookSettings.CloudOnsetHeight"/>), drifting with the wind; and the water left on the ground darkens it for minutes
    /// afterwards. Presentation only: the simulation knows nothing of it.
    /// </summary>
    public sealed class LaunchCloudPresenter : IFramePresenter
    {
        readonly IUniverseReader _universe;
        readonly IEngineReadout _engines;
        readonly ILaunchSiteFrame _site;
        readonly LaunchSiteView _view;
        readonly LaunchLookSettings _settings;
        readonly IEffectLighting _effects;
        float _wetness;

        public LaunchCloudPresenter(IUniverseReader universe, IEngineReadout engines, ILaunchSiteFrame site, LaunchSiteView view, LaunchLookSettings settings,
            IEffectLighting effects)
        {
            _universe = universe;
            _engines = engines;
            _site = site;
            _view = view;
            _settings = settings;
            _effects = effects;
        }

        public void Present(float frameSeconds)
        {
            LaunchCloudView cloud = _view.Cloud;
            if (cloud == null)
            {
                return;
            }

            SurfaceSiteFrame frame = _site.FrameAt(_universe.Time);
            float trench = 0f, mount = 0f;
            IReadOnlyList<IVehicleReader> vehicles = _universe.Vehicles;
            for (int v = 0; v < vehicles.Count; v++)
            {
                IVehicleReader vehicle = vehicles[v];
                if (vehicle.Situation == Situation.Destroyed || vehicle.ReferenceBody != _site.Body)
                {
                    continue;
                }

                Vector3d fromSite = vehicle.ReferencePosition - frame.Position;
                double up = Vector3d.Dot(fromSite, frame.Up);
                if ((fromSite - frame.Up * up).Magnitude > 400.0)
                {
                    continue;
                }

                double level = 0.0, lowest = double.MaxValue;
                int count = 0;
                for (int i = 0; i < vehicle.Parts.Count; i++)
                {
                    IPartReader part = vehicle.Parts[i];
                    lowest = System.Math.Min(lowest, Vector3d.Dot(vehicle.Attitude.Rotate(part.Position), frame.Up));
                    if (_engines.HasEngine(part))
                    {
                        level += _engines.Level(part);
                        count++;
                    }
                }

                if (count == 0 || level <= 0.0)
                {
                    continue;
                }

                // The nozzles' height over the site's point (where the vehicle's lowest point rests).
                float height = Mathf.Max(0f, (float)(up + lowest));
                float fed = (float)(level / count) * Mathf.Pow(Mathf.Clamp01(1f - height / _settings.CloudOnsetHeight), 1.5f);
                trench = Mathf.Max(trench, fed);
                mount = Mathf.Max(mount, fed * Mathf.Clamp01(1f - height / 60f));
            }

            cloud.SetEmission(trench, mount);
            Vector2 wind = _settings.Wind;
            cloud.SetWind(new Vector3(wind.x, 0f, wind.y));

            float dt = Mathf.Max(0f, frameSeconds);
            _wetness = trench > 0.15f
                ? _wetness + (1f - _wetness) * (1f - Mathf.Exp(-dt / Mathf.Max(0.1f, _settings.WetnessRise)))
                : _wetness * Mathf.Exp(-dt / Mathf.Max(1f, _settings.WetnessDecay));
            _effects.SetPadWetness(_wetness);
        }
    }
}

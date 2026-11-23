using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Sky;
using Spatium.Gameplay.Space;
using Spatium.Gameplay.Vehicles;
using Spatium.Services.Rendering;
using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// The launch cloud (Sprint 6 T2, volume S6 T9): while a vehicle's engines fire over the pad, the flame trench drives the bank out of
    /// its mouth (and the deflector's other face over the apron) and steam boils up round the mount — fed in proportion to the engines'
    /// level, falling off as the nozzles climb (<see cref="LaunchLookSettings.CloudOnsetHeight"/>); a column follows the vehicle up out
    /// of it while it is low; the whole drifts with the wind and is lit by the Sun and the brightest plume (<see cref="IPlumeGlow"/>,
    /// after <see cref="PlumeLightPresenter"/>). The water left on the ground darkens it for minutes afterwards. Presentation only: the
    /// simulation knows nothing of it.
    /// Eight collaborators (rules §1, justified): the Core read-outs it feeds from (universe, engines, site), the view it drives, its
    /// tunables, and the three lights the cloud is marched for and leaves its water on (effects, the plume's glow, the Sun) — splitting
    /// the light feed into its own presenter would only move the same reads one frame-order slot earlier.
    /// </summary>
    public sealed class LaunchCloudPresenter : IFramePresenter
    {
        readonly IUniverseReader _universe;
        readonly IEngineReadout _engines;
        readonly ILaunchSiteFrame _site;
        readonly LaunchSiteView _view;
        readonly LaunchLookSettings _settings;
        readonly IEffectLighting _effects;
        readonly IPlumeGlow _glow;
        readonly IFocusSunlight _sun;
        float _wetness;
        float _trench, _mount;

        public LaunchCloudPresenter(IUniverseReader universe, IEngineReadout engines, ILaunchSiteFrame site, LaunchSiteView view, LaunchLookSettings settings,
            IEffectLighting effects, IPlumeGlow glow, IFocusSunlight sun)
        {
            _universe = universe;
            _engines = engines;
            _site = site;
            _view = view;
            _settings = settings;
            _effects = effects;
            _glow = glow;
            _sun = sun;
        }

        public void Present(float frameSeconds)
        {
            LaunchCloudView cloud = _view.Cloud;
            if (cloud == null)
            {
                return;
            }

            SurfaceSiteFrame frame = _site.FrameAt(_universe.Time);
            float trench = 0f, mount = 0f, column = 0f;
            Vector3 columnSource = Vector3.zero;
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
                double east = Vector3d.Dot(fromSite, frame.East), north = Vector3d.Dot(fromSite, frame.North);
                if (east * east + north * north > _settings.CloudSiteRadius * (double)_settings.CloudSiteRadius)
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
                float mean = (float)(level / count);
                float fed = mean * Mathf.Pow(Mathf.Clamp01(1f - height / _settings.CloudOnsetHeight), _settings.CloudOnsetFalloff);
                trench = Mathf.Max(trench, fed);
                mount = Mathf.Max(mount, fed * Mathf.Clamp01(1f - height / _settings.MountBoilHeight));
                // The column: the cooled exhaust below the climbing vehicle, inside the cloud's box (the trail carries on above it).
                float climbing = mean * Mathf.Clamp01((height - _settings.ColumnStart) / _settings.ColumnRamp)
                                 * Mathf.Clamp01((_settings.ColumnTop - height) / _settings.ColumnRamp);
                if (climbing > column)
                {
                    column = climbing;
                    columnSource = new Vector3((float)east, Mathf.Max(_settings.ColumnStart, height - _settings.ColumnBelowNozzles), (float)north);
                }
            }

            // The deluge goes on boiling off the hot trench and apron for a while after the engines have climbed away.
            float dt = Mathf.Max(0f, frameSeconds);
            float linger = Mathf.Exp(-dt / Mathf.Max(0.1f, _settings.CloudLinger));
            _trench = Mathf.Max(trench, _trench * linger);
            _mount = Mathf.Max(mount, _mount * linger);
            cloud.SetEmission(_trench, _mount, column, columnSource);
            Vector2 wind = _settings.Wind;
            cloud.SetWind(new Vector3(wind.x, 0f, wind.y));
            cloud.SetLight(SceneSpace.ToScene(_sun.ToSun), _glow.BrightestPosition, _glow.BrightestCandela > 1f);
            cloud.Refresh();

            // Wetting follows the engines' own feed, not the lingering steam.
            _wetness = trench > _settings.WettingFeed
                ? _wetness + (1f - _wetness) * (1f - Mathf.Exp(-dt / Mathf.Max(0.1f, _settings.WetnessRise)))
                : _wetness * Mathf.Exp(-dt / Mathf.Max(1f, _settings.WetnessDecay));
            _effects.SetPadWetness(_wetness);
        }
    }
}

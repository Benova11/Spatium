using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;
using Spatium.Services.Audio;
using UnityEngine;

namespace Spatium.Gameplay.Audio
{
    /// <summary>
    /// The continuous part of the flight soundscape, driven each frame from the active vehicle's state: the booster and vacuum
    /// engine loops, the wind loop and the world bus's ducking. Physical, not scripted — airborne sound needs air, the
    /// structure-borne part stays in vacuum, the map ducks the world, rails warp silences it. Event sounds are
    /// <see cref="FlightAudioEvents"/>.
    /// </summary>
    public sealed class FlightAudioPresenter : IFramePresenter
    {
        /// <summary>The level below which the world bus counts as settled on its target.</summary>
        const float Settled = 0.0005f;

        readonly IUniverseReader _universe;
        readonly IOrbitReader _orbits;
        readonly IFlightAudioEnvironment _environment;
        readonly IFlightMixer _mixer;
        readonly IPartCatalog _catalog;
        readonly IAudioService _audio;
        readonly FlightAudioSettings _settings;
        readonly Dictionary<string, bool> _isBooster = new Dictionary<string, bool>();

        ILoopVoice _booster;
        ILoopVoice _vacuum;
        ILoopVoice _wind;
        float _worldGain = 1f;
        float _publishedWorldGain = -1f;

        public FlightAudioPresenter(IUniverseReader universe, IOrbitReader orbits, IFlightAudioEnvironment environment, IFlightMixer mixer,
            IPartCatalog catalog, IAudioService audio, FlightAudioSettings settings)
        {
            _universe = universe;
            _orbits = orbits;
            _environment = environment;
            _mixer = mixer;
            _catalog = catalog;
            _audio = audio;
            _settings = settings;
        }

        public void Present(float frameSeconds)
        {
            AcquireVoices();
            FadeWorldBus(frameSeconds);

            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle) || vehicle.Situation == Situation.Destroyed)
            {
                Silence();
                return;
            }

            ReadEngines(vehicle, out float boosterLevel, out float vacuumLevel);
            float air = _environment.AirFraction(vehicle.ReferenceBody, vehicle.Position.Magnitude);
            float distance = _environment.ListenerDistance;
            float cutoff = _mixer.EngineCutoff(air);

            _booster.Set(_mixer.EngineGain(boosterLevel, air, distance), _mixer.EnginePitch(boosterLevel), cutoff);
            _vacuum.Set(_mixer.EngineGain(vacuumLevel, air, distance), _mixer.EnginePitch(vacuumLevel), cutoff);

            double surfaceSpeed = _orbits.TryGet(vehicle.Id, out OrbitReadout readout) ? readout.Local.SurfaceSpeed : 0.0;
            float wind = _mixer.WindGain(air, surfaceSpeed);
            _wind.Set(wind, _mixer.WindPitch(wind), _settings.OpenCutoffHz);
        }

        void AcquireVoices()
        {
            if (_booster != null)
            {
                return;
            }

            _booster = _audio.AcquireLoop(_settings.BoosterLoop);
            _vacuum = _audio.AcquireLoop(_settings.VacuumLoop);
            _wind = _audio.AcquireLoop(_settings.WindLoop);
        }

        void FadeWorldBus(float frameSeconds)
        {
            float target = _mixer.WorldBusTarget(_environment.MapOpen, _environment.WarpRate, _environment.MaxPhysicsWarpRate);
            // A change of a whole 0..1 takes the fade time; the step is the same size up or down.
            float step = frameSeconds / Mathf.Max(_settings.WorldFadeSeconds, 0.01f);
            _worldGain = Mathf.MoveTowards(_worldGain, target, step);
            if (Mathf.Abs(_worldGain - _publishedWorldGain) > Settled)
            {
                _publishedWorldGain = _worldGain;
                _audio.SetBusGain(AudioBus.World, _worldGain);
            }
        }

        /// <summary>The thrust level of each engine class: summed throttle of the firing engines over the class's engine count.</summary>
        void ReadEngines(IVehicleReader vehicle, out float boosterLevel, out float vacuumLevel)
        {
            float boosterThrottle = 0f, vacuumThrottle = 0f;
            int boosters = 0, vacuums = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                IPartReader part = vehicle.Parts[i];
                IReadOnlyList<IPartModuleReader> modules = part.Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (!(modules[m] is IEngineModuleReader engine))
                    {
                        continue;
                    }

                    float throttle = engine.Ignited && !engine.FlamedOut ? (float)engine.Throttle : 0f;
                    if (IsBooster(part.DefinitionId, m))
                    {
                        boosters++;
                        boosterThrottle += throttle;
                    }
                    else
                    {
                        vacuums++;
                        vacuumThrottle += throttle;
                    }
                }
            }

            boosterLevel = boosters > 0 ? boosterThrottle / boosters : 0f;
            vacuumLevel = vacuums > 0 ? vacuumThrottle / vacuums : 0f;
        }

        /// <summary>An engine that still delivers most of its thrust at sea level is a booster; the rest are vacuum engines.</summary>
        bool IsBooster(string definitionId, int moduleIndex)
        {
            if (_isBooster.TryGetValue(definitionId, out bool booster))
            {
                return booster;
            }

            booster = false;
            if (_catalog.Get(definitionId).Modules[moduleIndex] is EngineModuleDefinition definition)
            {
                booster = definition.SeaLevelIsp >= definition.VacuumIsp * _settings.BoosterMinSeaLevelIspRatio;
            }

            _isBooster[definitionId] = booster;
            return booster;
        }

        void Silence()
        {
            _booster.Set(0f, 1f, _settings.OpenCutoffHz);
            _vacuum.Set(0f, 1f, _settings.OpenCutoffHz);
            _wind.Set(0f, 1f, _settings.OpenCutoffHz);
        }
    }
}

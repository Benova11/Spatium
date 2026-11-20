using System;
using MessagePipe;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.Services.Audio;

namespace Spatium.Gameplay.Audio
{
    /// <summary>
    /// The one-shot part of the flight soundscape: ignition, stage separation and vehicle destruction from the simulation's
    /// events (MessagePipe, rules §5, disposed with the scope), and the alert chime when the alert feed raises a new caution or
    /// warning (polled each frame — the feed is a read model, not a channel). Only the active vehicle makes sound; there is no
    /// HUD click hook yet, so <c>ui_tick</c> is not played.
    /// </summary>
    public sealed class FlightAudioEvents : IFramePresenter, IDisposable
    {
        readonly IUniverseReader _universe;
        readonly IAlertFeed _alerts;
        readonly IAudioService _audio;
        readonly FlightAudioSettings _settings;
        readonly IDisposable _subscriptions;
        int _lastAlertSerial = -1;

        public FlightAudioEvents(IUniverseReader universe, IAlertFeed alerts, IAudioService audio, FlightAudioSettings settings,
            ISubscriber<EngineStateChanged> engines, ISubscriber<StageSeparated> separations, ISubscriber<VehicleDestroyed> destroyed)
        {
            _universe = universe;
            _alerts = alerts;
            _audio = audio;
            _settings = settings;
            DisposableBagBuilder bag = DisposableBag.CreateBuilder();
            engines.Subscribe(OnEngine).AddTo(bag);
            separations.Subscribe(OnSeparated).AddTo(bag);
            destroyed.Subscribe(OnDestroyed).AddTo(bag);
            _subscriptions = bag.Build();
        }

        public void Dispose() => _subscriptions.Dispose();

        public void Present(float frameSeconds)
        {
            if (!_alerts.HasAlert || _alerts.Current.Serial == _lastAlertSerial)
            {
                return;
            }

            _lastAlertSerial = _alerts.Current.Serial;
            if (_alerts.Current.Level >= AlertLevel.Caution)
            {
                _audio.PlayOneShot(_settings.Alert, _settings.AlertGain);
            }
        }

        void OnEngine(EngineStateChanged e)
        {
            if (e.Change == EngineEvent.Ignited && e.Vehicle == _universe.ActiveVehicleId)
            {
                _audio.PlayOneShot(_settings.Ignition, _settings.IgnitionGain);
            }
        }

        void OnSeparated(StageSeparated e)
        {
            VehicleId active = _universe.ActiveVehicleId;
            if (e.Vehicle == active || e.Separated == active)
            {
                _audio.PlayOneShot(_settings.StageSeparation, _settings.SeparationGain);
            }
        }

        void OnDestroyed(VehicleDestroyed e)
        {
            if (e.Vehicle == _universe.ActiveVehicleId)
            {
                // The separation clang, low and muffled: the loss of the vehicle as the crew would hear it through the structure.
                _audio.PlayOneShot(_settings.StageSeparation, _settings.DestroyedGain, _settings.DestroyedPitch, _settings.DestroyedLowPassHz);
            }
        }
    }
}

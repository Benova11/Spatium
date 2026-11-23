using System;
using MessagePipe;
using Spatium.Core.Flight;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// Keeps the active alerts: raised by simulation events (MessagePipe) and by per-frame conditions read from the HUD
    /// model. Advisories expire, event cautions expire or clear when their stage separates, condition alerts hold while
    /// true, the loss warning is sticky (raised by VehicleLossAlerts). The store is AlertBoard; the vehicle's events (engines, separations,
    /// breaks, SOI changes) are <see cref="VehicleEventAlerts"/>', worded in <see cref="Present"/> after the model; the programs' are
    /// <see cref="ProgramAlerts"/>'. Fixed capacity, allocation-free except when an event names a new subject.
    /// Runs after <see cref="FlightHudModel"/> in the presenter order.
    /// </summary>
    public sealed class AlertFeed : IFramePresenter, IAlertFeed, IAlertSink, IDisposable
    {
        readonly IFlightHudModel _model;
        readonly AlertVehicleSources _vehicles;
        readonly ISimulationClockControl _clock;
        readonly IBodyPresentationCatalog _bodies;
        readonly HudSettings _settings;
        readonly IDisposable _subscriptions;
        readonly AlertBoard _board = new AlertBoard();
        readonly ProgramAlerts _programs;
        readonly VehicleEventAlerts _events;

        double _lastRequestedWarp = 1;
        bool _checkWarpRefusal;
        bool _aeroLoad;
        int _restores;

        public AlertFeed(IFlightHudModel model, AlertVehicleSources vehicles, ISimulationClockControl clock, IBodyPresentationCatalog bodies,
            HudSettings settings, AlertChannels channels)
        {
            _model = model;
            _vehicles = vehicles;
            _clock = clock;
            _bodies = bodies;
            _settings = settings;
            _programs = new ProgramAlerts(_board, model, settings);
            _events = new VehicleEventAlerts(_board, model, vehicles, bodies, settings, channels);
            _subscriptions = channels.Warp.Subscribe(OnWarp);
        }

        public bool HasAlert => _board.HasAlert;
        public HudAlert Current => _board.Current;
        public int OthersCount => _board.OthersCount;
        public AlertLevel HighestLevel => _board.HighestLevel;

        public void Dispose()
        {
            _subscriptions.Dispose();
            _events.Dispose();
        }

        public bool IsActive(AlertKind kind) => _board.IsActive(kind);

        void IAlertSink.Raise(AlertKind kind, AlertLevel level, string subject, string subject2, double value, double value2, int code, double value3,
            double value4) =>
            _board.Raise(kind, level, false, subject, subject2, value, value2,
                level == AlertLevel.Warning ? _settings.EventWarningSeconds : level == AlertLevel.Caution ? _settings.CautionSeconds : _settings.AdvisorySeconds,
                code, value3, value4);

        void IAlertSink.RaiseSticky(AlertKind kind, AlertLevel level, string subject, string subject2, double value, double value2, int code, double value3,
            double value4) =>
            _board.Raise(kind, level, true, subject, subject2, value, value2, float.PositiveInfinity, code, value3, value4);

        void IAlertSink.Hold(AlertKind kind, AlertLevel level, bool active, string subject, double value, double value2, int code, double value3,
            double value4) =>
            _board.Hold(kind, level, active, subject, string.Empty, value, value2, value3, value4, code);

        bool IAlertSink.TryTakeStructuralFailure(double since, out string part)
        {
            part = _events.LastBreakLabel;
            if (!(_events.LastBreakTime >= since))
            {
                return false;
            }

            _board.ClearKind(AlertKind.StructuralFailure);

            return true;
        }

        public void Present(float frameSeconds)
        {
            if (_vehicles.Restores.RestoreCount != _restores)
            {
                // A checkpoint restore keeps the vehicle id: nothing on the line is true of the restored state.
                _restores = _vehicles.Restores.RestoreCount;
                _board.ClearAll();
                _events.Reset();
            }

            _board.Expire(frameSeconds);
            EvaluateConditions();
            EvaluateAtmosphere();
            EvaluateStructure();
            _events.Evaluate();
            EvaluateWarpRefusal();
            _programs.Evaluate();
            _board.SelectCurrent();
        }

        void EvaluateConditions()
        {
            string body = _model.ReferenceBodyName;
            // Not on the ground, and not while climbing under thrust below the surface-frame ceiling (the model's rule).
            bool inFlight = _model.HasVehicle && !_model.VehicleLost && _model.TrajectoryAlertsArmed && _vehicles.Entry.Column != HudColumn.Entry;
            double periapsis = _model.PeriapsisAltitude;

            bool impact = inFlight && periapsis < 0 && !double.IsNaN(_model.TimeToImpact);
            _board.Hold(AlertKind.ImpactPredicted, AlertLevel.Warning, impact, body, string.Empty, periapsis, _model.TimeToImpact);

            bool atmosphere = inFlight && !impact && _model.AtmosphereHeight > 0 && periapsis >= 0
                              && periapsis < _model.AtmosphereHeight && _model.Altitude > _model.AtmosphereHeight;
            _board.Hold(AlertKind.PeriapsisInAtmosphere, AlertLevel.Caution, atmosphere, body, string.Empty, periapsis, double.NaN);

            if (_model.HasVehicle && _model.FrameChanged)
            {
                _board.Raise(AlertKind.SpeedFrameSwitched, AlertLevel.Advisory, false, body, string.Empty, 0, 0, _settings.AdvisorySeconds, (int)_model.Frame);
            }

            // The depletion caution quotes the thrust now.
            _board.SetValue(AlertKind.PropellantDepleted, _model.Thrust);
        }

        /// <summary>The air's alerts (spec §2.7): the q·α caution while it holds, and max-Q passed once, with the marker.</summary>
        void EvaluateAtmosphere()
        {
            bool live = _model.HasVehicle && !_model.VehicleLost && _model.InAir && _vehicles.Entry.Column != HudColumn.Entry;
            _aeroLoad = live && AerodynamicLoadRule.Caution(_aeroLoad, _model.QAlpha, _settings.QAlphaCaution, _settings.QAlphaClearFraction);
            _board.Hold(AlertKind.AerodynamicLoad, AlertLevel.Caution, _aeroLoad, _model.ReferenceBodyName, string.Empty, _model.DynamicPressure,
                _model.AngleOfAttack);

            if (_model.MaxQPassedThisFrame)
            {
                _board.Raise(AlertKind.MaxQPassed, AlertLevel.Advisory, false, _model.ReferenceBodyName, string.Empty, _model.MaxDynamicPressure,
                    _model.PeakDynamicPressureInEntry ? 1 : 0, _settings.AdvisorySeconds);
            }
        }

        /// <summary>The load margin's alert at the model's grade (<see cref="IFlightHudModel.LoadLevel"/>), naming where and what.</summary>
        void EvaluateStructure()
        {
            StructuralLoadLevel grade = _model.LoadLevel;
            bool active = _model.HasVehicle && !_model.VehicleLost && grade != StructuralLoadLevel.None;
            AlertLevel level = grade == StructuralLoadLevel.Warning ? AlertLevel.Warning : AlertLevel.Caution;
            _board.Hold(AlertKind.StructuralLoad, level, active, _model.LoadConnection, _model.LoadComponent, _model.StructuralLoad, double.NaN);
        }

        void EvaluateWarpRefusal()
        {
            // A press is judged a frame later, once the coordinator has applied (or capped) it.
            if (_checkWarpRefusal)
            {
                _checkWarpRefusal = false;
                if (_clock.RequestedWarpRate > _clock.WarpRate && _clock.WarpRate > 0)
                {
                    RaiseWarpLimited(_clock.WarpRate);
                }
            }

            if (_clock.RequestedWarpRate != _lastRequestedWarp)
            {
                _lastRequestedWarp = _clock.RequestedWarpRate;
                _checkWarpRefusal = true;
            }

            // UX gate S4: the advisory retires as soon as the limit no longer holds the warp below what was asked (it read `Warp limited to
            // 4x` at x100 000).
            if (_board.IsActive(AlertKind.WarpLimited) && (_model.WarpLimitReason == WarpLimitReason.None || _clock.WarpRate >= _clock.RequestedWarpRate))
            {
                _board.ClearKind(AlertKind.WarpLimited);
            }
        }

        /// <summary>"Warp limited to …", worded from the same limit the ladder shows (Core's <c>IWarpLimits</c>).</summary>
        void RaiseWarpLimited(double rate)
        {
            _board.Raise(AlertKind.WarpLimited, AlertLevel.Advisory, false, _model.WarpLimitBody, string.Empty, rate, _model.WarpLimitAltitude,
                _settings.AdvisorySeconds, (int)_model.WarpLimitReason);
        }

        void OnWarp(WarpRateChanged e)
        {
            if (e.To > 0 && e.To < _clock.RequestedWarpRate)
            {
                RaiseWarpLimited(e.To);
            }
        }
    }
}

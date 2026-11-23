using System;
using System.Collections.Generic;
using MessagePipe;
using Spatium.Core.Bodies;
using Spatium.Core.LifeSupport;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The living vehicle's event alerts (UX living-vehicle §5.2, §5.3, §5.5): Core's vehicle-system facts for the active vehicle, as they happen —
    /// the bus back, an appendage torn off, CO₂ removal stopped, a supply exhausted, a reserve opened, thirst, and the first loss and acquisition of
    /// signal per body (never above the pin warp; after that the row, the rails and the cockpit carry them: comms never nags). Facts are buffered
    /// by the subscription and raised in the frame, after the systems model has read the vehicle again.
    /// </summary>
    public sealed class SystemsEventAlerts : IFramePresenter, IDisposable
    {
        readonly ISystemsReadModel _model;
        readonly IAlertSink _alerts;
        readonly IFlightHudModel _hud;
        readonly SystemsAlertContext _context;
        readonly SystemsReadouts _readouts;
        readonly Spatium.Gameplay.Flight.ISystemsControls _controls;
        int _refusals;
        readonly IDisposable _subscription;
        readonly List<VehicleSystemEvent> _pending = new List<VehicleSystemEvent>();
        readonly List<BodyId> _lost = new List<BodyId>(), _acquired = new List<BodyId>();
        BodyId _lastOcculter;

        public SystemsEventAlerts(ISystemsReadModel model, IAlertSink alerts, IFlightHudModel hud, SystemsAlertContext context, SystemsReadouts readouts,
            ISubscriber<VehicleSystemEvent> events, Spatium.Gameplay.Flight.ISystemsControls controls)
        {
            _controls = controls;
            _model = model;
            _alerts = alerts;
            _hud = hud;
            _context = context;
            _readouts = readouts;
            _subscription = events.Subscribe(e =>
            {
                if (e.Vehicle == _context.Universe.ActiveVehicleId)
                {
                    _pending.Add(e);
                }
            });
        }

        public void Present(float frameSeconds)
        {
            SystemsRegime regime = _model.Regime;
            bool on = _model.HasVehicle && regime != SystemsRegime.Pad && regime != SystemsRegime.Lost && regime != SystemsRegime.None;
            for (int i = 0; on && i < _pending.Count; i++)
            {
                Raise(_pending[i], regime);
            }

            _pending.Clear();
            if (_controls.RefusalSerial != _refusals)
            {
                // UX §4: a refused deploy says why (the controls keep the refusal; the words are the alert table's).
                _refusals = _controls.RefusalSerial;
                _alerts.Raise(AlertKind.DeployRefused, AlertLevel.Advisory, string.Empty, string.Empty, _controls.RefusalAcceleration, _controls.RefusalLimit,
                    _controls.RefusalFamily * 10 + (int)_controls.Refusal);
            }
        }

        public void Dispose() => _subscription.Dispose();

        void Raise(in VehicleSystemEvent e, SystemsRegime regime)
        {
            LifeSupportReadout life = _model.Life;
            switch (e.Kind)
            {
                case VehicleSystemEventKind.BusRestored:
                    _alerts.Raise(AlertKind.BusRestored, AlertLevel.Advisory, string.Empty, string.Empty, e.Value, double.NaN, 0);
                    break;
                case VehicleSystemEventKind.AppendageLost:
                    bool antenna = _model.HasAppendages && _model.Appendages.Antenna.Count == 0 && _model.Appendages.Wings.Count > 0;
                    _alerts.Raise(AlertKind.AppendageLost, AlertLevel.Caution, antenna ? "High-gain antenna" : "Solar wing", string.Empty, e.Value,
                        _model.HasPower ? _model.Power.Generation : double.NaN, antenna ? 1 : 0);
                    break;
                case VehicleSystemEventKind.CarbonDioxideRemovalStopped:
                    _alerts.Raise(AlertKind.RemovalStopped, AlertLevel.Caution, string.Empty, string.Empty, life.CarbonDioxideRise, double.NaN, e.Cause);
                    break;
                case VehicleSystemEventKind.OxygenSupplyExhausted:
                    _alerts.Raise(AlertKind.SupplyExhausted, AlertLevel.Caution, string.Empty, string.Empty, life.OxygenPressure, life.OxygenFall, 0);
                    break;
                case VehicleSystemEventKind.WaterExhausted:
                    _alerts.Raise(AlertKind.SupplyExhausted, AlertLevel.Caution, string.Empty, string.Empty, WaterImpaired(),
                        WaterLost(), 1);
                    break;
                case VehicleSystemEventKind.CrewImpaired:
                    if (e.Cause == (int)CrewLossCause.Dehydration)
                    {
                        _alerts.Raise(AlertKind.CrewImpaired, AlertLevel.Warning, string.Empty, string.Empty, WaterLost() - WaterImpaired(), double.NaN, e.Cause);
                    }

                    break;
                case VehicleSystemEventKind.ReserveOpened:
                    RaiseReserve(in life);
                    break;
                case VehicleSystemEventKind.SignalLost:
                    if (Comms(regime, _lost, e.Body))
                    {
                        _lastOcculter = e.Body;
                        double aos = _model.HasComms ? _model.Comms.AosIn : double.NaN;
                        _alerts.Raise(AlertKind.SignalChange, AlertLevel.Advisory, _readouts.BodyName(e.Body), string.Empty, aos, double.NaN, e.Body.IsNone ? 1 : 0);
                    }

                    break;
                case VehicleSystemEventKind.SignalAcquired:
                    if (Comms(regime, _acquired, _lastOcculter))
                    {
                        string station = _model.HasComms ? _model.Comms.Link.Station : null;
                        _alerts.Raise(AlertKind.SignalChange, AlertLevel.Advisory, station ?? string.Empty, string.Empty,
                            _model.HasComms ? _model.Comms.Link.LightTime : double.NaN, double.NaN, 2);
                    }

                    break;
            }
        }

        /// <summary>UX §5.5: only the first LOS (AOS) per body per flight, never above the pin warp, never inside the entry.</summary>
        bool Comms(SystemsRegime regime, List<BodyId> seen, BodyId body)
        {
            if (regime == SystemsRegime.Entry || _hud.WarpEffective > _context.Settings.SystemsPinMaxWarp || seen.Contains(body))
            {
                return false;
            }

            seen.Add(body);
            return true;
        }

        /// <summary><c>Service oxygen empty - capsule reserve opened, 5.0 kg (2d 23h)</c>: the pool whose reserve is now open.</summary>
        void RaiseReserve(in LifeSupportReadout life)
        {
            for (int i = 0; life.Pools != null && i < life.Pools.Count; i++)
            {
                PoolReadout pool = life.Pools[i];
                int code = pool.Resource == LifeSupportResources.Oxygen ? 0 : pool.Resource == LifeSupportResources.Water ? 1
                    : pool.Resource == LifeSupportResources.LithiumHydroxide ? 2 : -1;
                if (code >= 0 && !(pool.Primary > 0) && pool.Reserve > 0)
                {
                    _alerts.Raise(AlertKind.ReserveOpened, AlertLevel.Advisory, string.Empty, string.Empty, pool.Reserve, pool.EmptyIn, code);
                    return;
                }
            }
        }

        double WaterImpaired() => _context.Levels.Life.WaterImpaired;

        double WaterLost() => _context.Levels.Life.WaterLost;
    }
}

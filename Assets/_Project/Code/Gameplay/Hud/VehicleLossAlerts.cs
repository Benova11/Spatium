using System;
using MessagePipe;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>What lost the vehicle, as the loss line names it (the <see cref="AlertKind.VehicleDestroyed"/> code).</summary>
    public enum VehicleLoss
    {
        /// <summary>Hit the surface (values: speed m/s).</summary>
        Impact,

        /// <summary>A hull built to come down hit harder than it takes (UX return-and-entry §12; values: speed, the hull's limit m/s).</summary>
        HullImpact,

        /// <summary>The heat shield failed and what it protected burned (§12; values: the bondline limit K, the altitude m).</summary>
        BurnThrough,

        /// <summary>Burned up without a heat shield failing first (values: the altitude m).</summary>
        BurnedUp,

        /// <summary>
        /// Burned up flying apex-first: the heat shield more than a right angle off the airflow when it overheated (UX gate B8; values: the
        /// altitude m, the shield's angle off the airflow rad).
        /// </summary>
        BurnedUpApexFirst,
    }

    /// <summary>
    /// The loss of the active vehicle as the vehicle-lost panel reads it (UX gate B8): the cause and its numbers (the same the loss line
    /// words), and the flight's peaks it was lost with — heat flux, the hottest bondline and its limit. <see cref="Serial"/> moves on each
    /// loss.
    /// </summary>
    public interface IVehicleLossReadout
    {
        int Serial { get; }
        VehicleLoss Kind { get; }
        double Value { get; }
        double Value2 { get; }
        string Body { get; }

        /// <summary>Peak stagnation heat flux in the air this flight, W/m² (NaN without one).</summary>
        double PeakHeatFlux { get; }

        /// <summary>The hottest bondline reading this flight and its limit, K (NaN without a shield).</summary>
        double PeakBond { get; }

        double BondLimit { get; }
    }

    /// <summary>
    /// The vehicle-lost line (split from <see cref="AlertFeed"/>, S5 T5; UX return-and-entry §12): a sticky warning when the active vehicle
    /// is destroyed, naming its physics — a capsule's ground impact against its hull limit, a heat-shield burn-through (a shield lost by
    /// burn-through or over-flux earlier in the same flight, then the capsule overheating) with the bondline limit and the altitude, burning
    /// up, or a plain surface impact. Numbers are Core's (the touchdown report's hull limits, the entry read-out's limit); the last frame's
    /// speed and altitude stand in where the event has none.
    /// </summary>
    public sealed class VehicleLossAlerts : IFramePresenter, IDisposable, IVehicleLossReadout
    {
        /// <summary>The shield was off the airflow (beyond the §8.2 warning's angle) when the vehicle overheated: it burned up apex-first.</summary>
        bool _shieldOff;

        readonly IFlightHudModel _hud;
        readonly IEntryHudModel _entry;
        readonly IUniverseReader _universe;
        readonly ITouchdownLimitsReader _touchdowns;
        readonly IAlertSink _sink;
        readonly IDisposable _subscription;
        readonly ISimulationCheckpoints _restores;
        int _restoreCount;
        double _speed = double.NaN, _altitude = double.NaN, _bondLimit = double.NaN, _shieldFailedAt = double.NaN, _shieldAngle = double.NaN;
        double _peakFlux = double.NaN, _peakBond = double.NaN;
        string _body = string.Empty;

        public int Serial { get; private set; }
        public VehicleLoss Kind { get; private set; }
        public double Value { get; private set; } = double.NaN;
        public double Value2 { get; private set; } = double.NaN;
        public string Body { get; private set; } = string.Empty;
        public double PeakHeatFlux { get; private set; } = double.NaN;
        public double PeakBond { get; private set; } = double.NaN;
        public double BondLimit { get; private set; } = double.NaN;

        public VehicleLossAlerts(IFlightHudModel hud, IEntryHudModel entry, IUniverseReader universe, ITouchdownLimitsReader touchdowns, IAlertSink sink,
            ISubscriber<VehicleDestroyed> destroyed, ISimulationCheckpoints restores)
        {
            _restores = restores;
            _hud = hud;
            _entry = entry;
            _universe = universe;
            _touchdowns = touchdowns;
            _sink = sink;
            _subscription = destroyed.Subscribe(OnDestroyed);
        }

        public void Dispose() => _subscription.Dispose();

        public void Present(float frameSeconds)
        {
            if (_restores.RestoreCount != _restoreCount)
            {
                // A checkpoint restore: a shield lost after it never was.
                _restoreCount = _restores.RestoreCount;
                _shieldFailedAt = double.NaN;
                _peakFlux = _peakBond = double.NaN;
            }

            if (!_hud.HasVehicle || _hud.VehicleLost)
            {
                return;
            }

            _speed = double.IsNaN(_hud.SpeedSurface) ? _speed : _hud.SpeedSurface;
            _altitude = _hud.Altitude;
            _body = _hud.ReferenceBodyName;
            _bondLimit = double.IsNaN(_entry.BondLimit) ? _bondLimit : _entry.BondLimit;
            _shieldAngle = double.IsNaN(_entry.ShieldAngle) ? _shieldAngle : _entry.ShieldAngle;
            _shieldOff = double.IsNaN(_entry.ShieldAngle) ? _shieldOff : _entry.ShieldOffAirflow;
            _peakFlux = Max(_peakFlux, _entry.HeatFlux);
            _peakBond = Max(_peakBond, _entry.BondTemperature);
            if (_hud.InAir == false && _entry.Column != HudColumn.Entry)
            {
                // Out of the air and away from an entry: a shield lost long ago is not this flight's.
                _shieldFailedAt = double.NaN;
                _shieldAngle = double.NaN;
            }
        }

        void OnDestroyed(VehicleDestroyed e)
        {
            bool shieldCause = e.Cause == DestructionCause.HeatShieldBurnThrough || e.Cause == DestructionCause.HeatShieldOverload;
            if (e.Vehicle != _universe.ActiveVehicleId)
            {
                // A shield breaking off the active vehicle goes away as a piece of its own: remembered for the loss that follows.
                if (shieldCause && _entry.Column == HudColumn.Entry)
                {
                    _shieldFailedAt = e.Time;
                }

                return;
            }

            if (shieldCause || (e.Cause == DestructionCause.Overheated && !double.IsNaN(_shieldFailedAt)))
            {
                Raise(VehicleLoss.BurnThrough, _bondLimit, _altitude);
            }
            else if (e.Cause == DestructionCause.Overheated && _shieldOff)
            {
                Raise(VehicleLoss.BurnedUpApexFirst, _altitude, _shieldAngle);
            }
            else if (e.Cause == DestructionCause.Overheated)
            {
                Raise(VehicleLoss.BurnedUp, _altitude, double.NaN);
            }
            else
            {
                double speed = e.ImpactSpeed > 0 ? e.ImpactSpeed : _speed;
                bool hull = _touchdowns.TryGetHullDestructionSpeed(e.Vehicle, out double limit);
                Raise(hull ? VehicleLoss.HullImpact : VehicleLoss.Impact, speed, hull ? limit : double.NaN);
            }
        }

        void Raise(VehicleLoss loss, double value, double value2)
        {
            Kind = loss;
            Value = value;
            Value2 = value2;
            Body = _body;
            PeakHeatFlux = _peakFlux;
            PeakBond = _peakBond;
            BondLimit = _bondLimit;
            Serial++;
            _sink.RaiseSticky(AlertKind.VehicleDestroyed, AlertLevel.Warning, _body, string.Empty, value, value2, (int)loss);
        }

        static double Max(double peak, double value) => double.IsNaN(value) ? peak : double.IsNaN(peak) || value > peak ? value : peak;
    }

    /// <summary>
    /// The hull limit a destroyed vehicle's last touchdown was judged against (the loss line's "capsule limit 9 m/s"): from Core's
    /// touchdown report, for a vehicle without legs (a capsule's own hull data).
    /// </summary>
    public interface ITouchdownLimitsReader
    {
        bool TryGetHullDestructionSpeed(VehicleId vehicle, out double speed);
    }

    /// <summary>The reference <see cref="ITouchdownLimitsReader"/> over Core's touchdown reader.</summary>
    public sealed class TouchdownLimitsReader : ITouchdownLimitsReader
    {
        readonly Spatium.Core.Contact.ITouchdownReader _touchdowns;

        public TouchdownLimitsReader(Spatium.Core.Contact.ITouchdownReader touchdowns)
        {
            _touchdowns = touchdowns;
        }

        public bool TryGetHullDestructionSpeed(VehicleId vehicle, out double speed)
        {
            speed = double.NaN;
            if (!_touchdowns.TryGetLastTouchdown(vehicle, out TouchdownReport report) || report.Legs.Count > 0 || double.IsNaN(report.HullDestructionSpeed))
            {
                return false;
            }

            speed = report.HullDestructionSpeed;
            return true;
        }
    }
}

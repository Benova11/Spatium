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
    }

    /// <summary>
    /// The vehicle-lost line (split from <see cref="AlertFeed"/>, S5 T5; UX return-and-entry §12): a sticky warning when the active vehicle
    /// is destroyed, naming its physics — a capsule's ground impact against its hull limit, a heat-shield burn-through (a shield lost by
    /// burn-through or over-flux earlier in the same flight, then the capsule overheating) with the bondline limit and the altitude, burning
    /// up, or a plain surface impact. Numbers are Core's (the touchdown report's hull limits, the entry read-out's limit); the last frame's
    /// speed and altitude stand in where the event has none.
    /// </summary>
    public sealed class VehicleLossAlerts : IFramePresenter, IDisposable
    {
        readonly IFlightHudModel _hud;
        readonly IEntryHudModel _entry;
        readonly IUniverseReader _universe;
        readonly ITouchdownLimitsReader _touchdowns;
        readonly IAlertSink _sink;
        readonly IDisposable _subscription;
        readonly ISimulationCheckpoints _restores;
        int _restoreCount;
        double _speed = double.NaN, _altitude = double.NaN, _bondLimit = double.NaN, _shieldFailedAt = double.NaN;
        string _body = string.Empty;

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
            }

            if (!_hud.HasVehicle || _hud.VehicleLost)
            {
                return;
            }

            _speed = double.IsNaN(_hud.SpeedSurface) ? _speed : _hud.SpeedSurface;
            _altitude = _hud.Altitude;
            _body = _hud.ReferenceBodyName;
            _bondLimit = double.IsNaN(_entry.BondLimit) ? _bondLimit : _entry.BondLimit;
            if (_hud.InAir == false && _entry.Column != HudColumn.Entry)
            {
                // Out of the air and away from an entry: a shield lost long ago is not this flight's.
                _shieldFailedAt = double.NaN;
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

        void Raise(VehicleLoss loss, double value, double value2) =>
            _sink.RaiseSticky(AlertKind.VehicleDestroyed, AlertLevel.Warning, _body, string.Empty, value, value2, (int)loss);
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

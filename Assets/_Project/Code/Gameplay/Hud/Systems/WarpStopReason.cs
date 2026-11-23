using System;
using MessagePipe;
using Spatium.Core.Simulation;
using Spatium.Core.VehicleSystems;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The level a forecast warp stop speaks at (UX living-vehicle §7 "in the alert's colour and shape"): the one table. A lead before a consequence
    /// is a caution at the long lead and a warning at the short one; a consequence that kills or ends control is a warning; a level crossed takes
    /// the CO₂ table's grade; a restart is an advisory.
    /// </summary>
    public static class SystemsStopLevels
    {
        public static AlertLevel Of(in VehicleSystemEvent reason, SystemsLevelRules levels)
        {
            switch (reason.Kind)
            {
                case VehicleSystemEventKind.ConsequenceAhead:
                    return levels.Lead(reason.Value) == ReadoutLevel.Warning ? AlertLevel.Warning : AlertLevel.Caution;
                case VehicleSystemEventKind.BusDead:
                case VehicleSystemEventKind.CrewLost:
                case VehicleSystemEventKind.CrewImpaired:
                case VehicleSystemEventKind.CabinOxygenLow:
                case VehicleSystemEventKind.RcsEmpty:
                    return AlertLevel.Warning;
                case VehicleSystemEventKind.CarbonDioxideLevel:
                    var warnings = levels.Life.CarbonDioxideWarnings;
                    return warnings.Count > 1 && reason.Value >= warnings[1] ? AlertLevel.Warning : AlertLevel.Caution;
                case VehicleSystemEventKind.RcsLow:
                    return reason.Value <= levels.Attitude.Warning ? AlertLevel.Warning : AlertLevel.Caution;
                case VehicleSystemEventKind.BusRestored:
                case VehicleSystemEventKind.ReserveOpened:
                    return AlertLevel.Advisory;
                default:
                    return AlertLevel.Caution;
            }
        }
    }

    /// <summary>Why warp just stopped, for the few seconds the reason shows under the ladder (UX living-vehicle §7).</summary>
    public interface IWarpStopReason
    {
        /// <summary>A systems stop dropped warp within the last <see cref="HudSettings.WarpStopReasonSeconds"/> of wall time.</summary>
        bool Active { get; }

        /// <summary>The stop's event (a <c>ConsequenceAhead</c> lead carries its subject); its level by <see cref="SystemsStopLevels"/>.</summary>
        VehicleSystemEvent Reason { get; }

        AlertLevel Level { get; }

        /// <summary>Simulation time of the stop, s.</summary>
        double Time { get; }

        /// <summary>Changes with each new stop.</summary>
        int Serial { get; }
    }

    /// <summary>
    /// The reference <see cref="IWarpStopReason"/>: a warp drop at the systems model's forecast stop (the clock clamps there, never overshoots) is
    /// that stop; the reason holds for its wall-time span. The drop is matched to the stop the model held when it happened.
    /// </summary>
    public sealed class WarpStopReason : IWarpStopReason, IFramePresenter, IDisposable
    {
        readonly ISystemsReadModel _model;
        readonly SystemsLevelRules _levels;
        readonly HudSettings _settings;
        readonly IDisposable _subscription;
        float _left;

        public WarpStopReason(ISystemsReadModel model, SystemsLevelRules levels, HudSettings settings, ISubscriber<WarpRateChanged> warp)
        {
            _model = model;
            _levels = levels;
            _settings = settings;
            _subscription = warp.Subscribe(OnWarp);
        }

        public bool Active => _left > 0;
        public VehicleSystemEvent Reason { get; private set; }
        public AlertLevel Level { get; private set; }
        public double Time { get; private set; }
        public int Serial { get; private set; }

        public void Present(float frameSeconds) => _left = Math.Max(0f, _left - frameSeconds);

        public void Dispose() => _subscription.Dispose();

        void OnWarp(WarpRateChanged e)
        {
            // A forecast stop within a second of simulation time of the drop (the jump's boundary is the stop itself).
            if (!(e.To < e.From) || !_model.HasStop || Math.Abs(e.Time - _model.Stop.Time) > 1.0)
            {
                return;
            }

            Reason = _model.Stop.Reason;
            Level = SystemsStopLevels.Of(Reason, _levels);
            Time = e.Time;
            Serial++;
            _left = _settings.WarpStopReasonSeconds;
        }
    }
}

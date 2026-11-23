using Spatium.Core.Mission;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>How the mission the summary closes ended (S5 T8; producer decision: over the crew limit ends the mission, the vehicle is not lost).</summary>
    public enum MissionEnding
    {
        Completed,
        CrewLimitExceeded,
    }

    /// <summary>
    /// The mission-complete panel's read model (UX return-and-entry §10.4): shown a few seconds after a splashdown or landing within the
    /// limits — never after a loss or a revert — until dismissed; its numbers are Core's mission record (legs, times, the Moon's and the
    /// Earth's milestones), never UI bookkeeping.
    /// </summary>
    public interface IMissionSummaryModel
    {
        bool Shown { get; }

        /// <summary>The live mission record (read only).</summary>
        MissionRecord Record { get; }

        string VehicleName { get; }

        /// <summary>
        /// The crew's load (UX §12, §20.1; producer decision: over the 12 g limit ends the mission, the vehicle is not destroyed): an
        /// exceedance makes the panel the mission's end, not its completion (S5 T8).
        /// </summary>
        CrewLoadReadout Crew { get; }

        /// <summary>The ending the panel announces: an exceedance of the crew limit ends the mission.</summary>
        MissionEnding Ending { get; }

        /// <summary>Closes the panel (Esc, or after the flight goes on).</summary>
        void Dismiss();
    }

    /// <inheritdoc cref="IMissionSummaryModel"/>
    public sealed class MissionSummaryModel : IMissionSummaryModel, IFramePresenter, Spatium.Gameplay.Map.IEscapeStep
    {
        /// <summary>UX §10.4: "shown 4 s after a successful splashdown".</summary>
        const float Delay = 4f;

        readonly IEntryHudModel _entry;
        readonly IFlightHudModel _hud;
        readonly IMissionRecordReader _mission;
        int _serial = -1;
        float _since = float.NegativeInfinity;
        bool _dismissed;

        public MissionSummaryModel(IEntryHudModel entry, IFlightHudModel hud, IMissionRecordReader mission)
        {
            _entry = entry;
            _hud = hud;
            _mission = mission;
        }

        public bool Shown { get; private set; }
        public MissionRecord Record => _mission.Record;
        public string VehicleName => _hud.VehicleName ?? string.Empty;
        public CrewLoadReadout Crew => _entry.Crew;
        public MissionEnding Ending => _entry.Crew.Exceedances > 0 ? MissionEnding.CrewLimitExceeded : MissionEnding.Completed;

        public void Dismiss() => _dismissed = true;

        /// <summary>Esc closes the panel before the flight menu opens (UX §10.4).</summary>
        public bool TryStepBack()
        {
            if (!Shown)
            {
                return false;
            }

            Dismiss();
            Shown = false;
            return true;
        }

        public void Present(float frameSeconds)
        {
            TouchdownReport report = _entry.Splash;
            if (_entry.SplashSerial != _serial)
            {
                _serial = _entry.SplashSerial;
                _since = 0f;
                _dismissed = false;
            }

            _since += frameSeconds;
            bool down = _entry.Column == HudColumn.Entry && _entry.Down && report != null && report.Outcome != TouchdownOutcome.Destroyed;
            Shown = down && !_hud.VehicleLost && _since >= Delay && !_dismissed;
        }
    }
}

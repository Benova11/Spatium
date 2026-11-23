using Spatium.Core.Mission;
using Spatium.Core.Bodies;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The mission-complete panel's read model (UX return-and-entry §10.4, gate B9, S13): shown once the splashdown moment's camera ease is
    /// done (<see cref="ISplashMoment.SummaryDue"/>) — never after a loss or a revert — until dismissed. Its rows, totals and ending are
    /// Core's (<see cref="IMissionSummaryRules"/> over the mission record); the entry's limits are the entry model's (Core's data). Never
    /// formatted here.
    /// </summary>
    public interface IMissionSummaryModel
    {
        bool Shown { get; }

        /// <summary>The live mission record (read only).</summary>
        MissionRecord Record { get; }

        string VehicleName { get; }

        /// <summary>The crew's load (UX §12, §20.1): an exceedance makes the panel the mission's end (<see cref="MissionEnding.EndedCrewLimit"/>).</summary>
        CrewLoadReadout Crew { get; }

        /// <summary>How the mission ended (Core's table of endings).</summary>
        MissionEnding Ending { get; }

        /// <summary>The leg rows (filled when the panel opens; legs with nothing planned or flown are left out).</summary>
        int Rows(MissionSummaryRow[] into);

        MissionSummaryTotals Totals { get; }

        /// <summary>The entry corridor of the body come home to (the ENTRY line's limits).</summary>
        EntryCorridor Corridor { get; }

        /// <summary>The crew's g limit, m/s² (+∞ without crew).</summary>
        double CrewLimit { get; }

        /// <summary>Ablator left and at the start, kg (NaN without a shield).</summary>
        double Ablator { get; }

        double AblatorInitial { get; }

        /// <summary>Closes the panel (Esc, or after the flight goes on).</summary>
        void Dismiss();
    }

    /// <inheritdoc cref="IMissionSummaryModel"/>
    public sealed class MissionSummaryModel : IMissionSummaryModel, IFramePresenter, Spatium.Gameplay.Map.IEscapeStep
    {
        readonly IEntryHudModel _entry;
        readonly IFlightHudModel _hud;
        readonly IMissionRecordReader _mission;
        readonly IMissionSummaryRules _rules;
        readonly ISplashMoment _moment;
        int _serial = -1;
        bool _dismissed;

        public MissionSummaryModel(IEntryHudModel entry, IFlightHudModel hud, IMissionRecordReader mission, IMissionSummaryRules rules, ISplashMoment moment)
        {
            _entry = entry;
            _hud = hud;
            _mission = mission;
            _rules = rules;
            _moment = moment;
        }

        public bool Shown { get; private set; }
        public MissionRecord Record => _mission.Record;
        public string VehicleName => _hud.VehicleName ?? string.Empty;
        public CrewLoadReadout Crew => _entry.Crew;
        public MissionEnding Ending => _rules.Ending(_mission.Record, _entry.Crew.Exceedances);
        public int Rows(MissionSummaryRow[] into) => _rules.Rows(_mission.Record, into);
        public MissionSummaryTotals Totals => _rules.Totals(_mission.Record);
        public EntryCorridor Corridor => _entry.Corridor;
        public double CrewLimit => _entry.CrewLimit;
        public double Ablator => _entry.Ablator;
        public double AblatorInitial => _entry.AblatorInitial;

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
            if (_moment.Serial != _serial)
            {
                _serial = _moment.Serial;
                _dismissed = false;
            }

            Shown = _moment.SummaryDue && !_dismissed;
        }
    }
}

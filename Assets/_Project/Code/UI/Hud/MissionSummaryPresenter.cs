using System;
using System.Globalization;
using System.Text;
using Spatium.Core.Math;
using Spatium.Core.Mission;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The mission-complete panel (UX return-and-entry §10.4): shown while <see cref="IMissionSummaryModel.Shown"/>, its words from the mission
    /// record (<see cref="MissionSummaryText"/>) built once each time it opens; <c>Enter</c> or the button returns to the hall, <c>M</c> or the
    /// button opens the map, <c>Esc</c> closes it (the model's escape layer). No score.
    /// </summary>
    public sealed class MissionSummaryPresenter : IFramePresenter, IDisposable
    {
        readonly EntryHudView _view;
        readonly IMissionSummaryModel _model;
        readonly ISessionInput _input;
        readonly ISessionCommands _session;
        readonly IViewModeCommands _viewMode;
        readonly MissionSummaryText _text;
        bool _bound, _shown;

        public MissionSummaryPresenter(EntryHudView view, IMissionSummaryModel model, ISessionInput input, ISessionCommands session,
            IViewModeCommands viewMode, IUnitFormatter format)
        {
            _view = view;
            _model = model;
            _input = input;
            _session = session;
            _viewMode = viewMode;
            _text = new MissionSummaryText(format);
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            if (!_bound)
            {
                _bound = true;
                _view.SummaryHallClicked += ReturnToHall;
                _view.SummaryMapClicked += OpenMap;
            }

            bool shown = _model.Shown;
            if (shown != _shown)
            {
                _shown = shown;
                _view.SetSummary(shown ? _text.Title(_model.VehicleName, _model.Ending) : null, shown ? _text.Body(_model.Record, _model.Ending, _model.Crew) : null);
            }

            if (shown && _input.Read().Confirm)
            {
                ReturnToHall();
            }
        }

        public void Dispose()
        {
            if (_bound)
            {
                _view.SummaryHallClicked -= ReturnToHall;
                _view.SummaryMapClicked -= OpenMap;
            }
        }

        void ReturnToHall()
        {
            if (_session.CameFromAssembly) _session.RevertToAssembly(); else _session.ExitToEntry();
        }

        void OpenMap()
        {
            _model.Dismiss();
            _viewMode.SetMapOpen(true);
        }
    }

    /// <summary>The mission summary's words (UX return-and-entry §10.4): the legs (planned, used) and the milestones, from the record.</summary>
    public sealed class MissionSummaryText
    {
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        readonly IUnitFormatter _format;
        readonly FormattedValue _a = new FormattedValue(), _b = new FormattedValue();

        public MissionSummaryText(IUnitFormatter format)
        {
            _format = format;
        }

        /// <summary><c>MISSION COMPLETE — LV-9</c>; after a crew-limit exceedance <c>MISSION ENDED — CREW LIMIT EXCEEDED — LV-9</c> (S5 T8, UX §12).</summary>
        public string Title(string vehicle, MissionEnding ending) =>
            (ending == MissionEnding.CrewLimitExceeded ? "MISSION ENDED  —  CREW LIMIT EXCEEDED  —  " : "MISSION COMPLETE  —  ") + vehicle;

        public string Body(MissionRecord record, MissionEnding ending, in CrewLoadReadout crew)
        {
            var text = new StringBuilder(512);
            if (ending == MissionEnding.CrewLimitExceeded)
            {
                text.Append("Crew limit exceeded - ").Append(EntryText.G(crew.LastExceedancePeak)).Append(" g for ")
                    .Append(System.Math.Round(crew.LastExceedanceDuration).ToString("0", Invariant)).Append("s (limit ")
                    .Append(EntryText.G(crew.Limit.Acceleration).Replace(".0", string.Empty)).Append(" g) - the mission ends; the capsule came down whole\n\n");
            }

            _format.Utc(record.LaunchTime, _a);
            text.Append("Launched ").Append(_a.Text).Append(_a.Unit.Length > 0 ? " " + _a.Unit : string.Empty);
            if (record.TryGetFirst(MissionEventKind.Splashdown, out MissionEvent splash))
            {
                _format.Utc(splash.Time, _b);
                text.Append("     Splashdown ").Append(_b.Text).Append(_b.Unit.Length > 0 ? " " + _b.Unit : string.Empty);
                _format.TimeTo(splash.Time - record.LaunchTime, _a);
                text.Append("\nMission elapsed  ").Append(_a.Text);
            }

            text.Append("\n\nLEG                       PLANNED        USED");
            foreach (MissionLegTotal leg in record.Legs)
            {
                string planned = double.IsNaN(leg.Planned) || leg.Planned <= 0 ? "—" : leg.Planned.ToString("#,0", Invariant).Replace(",", " ");
                text.Append('\n').Append(LegName(leg.LegId).PadRight(24)).Append(planned.PadLeft(9))
                    .Append((leg.Used.ToString("#,0", Invariant).Replace(",", " ") + " m/s").PadLeft(16));
            }

            if (record.TryGetFirst(MissionEventKind.Landing, out MissionEvent landing))
            {
                text.Append("\n\nMoon   ").Append(EntryText.Position(landing.Latitude * MathD.RadiansToDegrees, landing.Longitude * MathD.RadiansToDegrees));
                if (!double.IsNaN(landing.Value3))
                {
                    _format.Distance(landing.Value3, _a);
                    text.Append("  ").Append(AlertText.WithUnit(_a)).Append(" from the site");
                }
            }

            if (record.TryGetFirst(MissionEventKind.Splashdown, out splash))
            {
                text.Append(landing.Kind == MissionEventKind.None ? "\n\n" : "\n").Append("Earth  ")
                    .Append(EntryText.Position(splash.Latitude * MathD.RadiansToDegrees, splash.Longitude * MathD.RadiansToDegrees))
                    .Append(splash.Surface == Spatium.Core.Terrain.SurfaceKind.Water ? " ocean" : " land");
                if (record.TryGetFirst(MissionEventKind.EntryInterface, out MissionEvent ei))
                {
                    _format.FlightPathAngle(ei.Value2, _a);
                    text.Append(" · entry ").Append(AlertText.WithUnit(_a));
                }

                text.Append(" · peak ").Append(EntryText.G(splash.Value2)).Append(" g");
                _format.HeatFlux(splash.Value3, _b);
                text.Append(" · ").Append(AlertText.WithUnit(_b));
            }

            return text.ToString();
        }

        static string LegName(string id) => id switch
        {
            "ascent" => "Ascent to orbit",
            "tli" => "TLI",
            "loi" => "Lunar orbit insertion",
            "mcc_out" => "Mid-course (out)",
            "lunar_ascent" => "Lunar ascent",
            "tei" => "TEI",
            "mcc_return" => "Mid-course (return)",
            _ => id,
        };
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Gameplay.Company.Board;
using Spatium.Gameplay.Company.Flow;
using Spatium.Services.Diagnostics;
using Spatium.Services.Playtest;
using Spatium.Services.Runtime;
using Spatium.Services.Time;
using VContainer.Unity;

namespace Spatium.Gameplay.Company.Playtest
{
    /// <summary>The company year as the playtest log reads it, as one dependency: its date, its name and seed, the screen that is up, time as it runs.</summary>
    public sealed class PlaytestCompany
    {
        public PlaytestCompany(ICompanyStateSource state, ICompanyCalendar calendar, ICompanyScreenReader screens, ITimeRunReader time)
        {
            State = state ?? throw new ArgumentNullException(nameof(state));
            Calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
            Screens = screens ?? throw new ArgumentNullException(nameof(screens));
            Time = time ?? throw new ArgumentNullException(nameof(time));
        }

        public ICompanyStateSource State { get; }
        public ICompanyCalendar Calendar { get; }
        public ICompanyScreenReader Screens { get; }
        public ITimeRunReader Time { get; }
    }

    /// <summary>The session's clocks and what the build calls itself, as one dependency.</summary>
    public sealed class PlaytestSession
    {
        public PlaytestSession(ITimeProvider time, IWallClock wall, IBuildIdentity build, IPlaytestLogLocation location, ILogService log)
        {
            Time = time ?? throw new ArgumentNullException(nameof(time));
            Wall = wall ?? throw new ArgumentNullException(nameof(wall));
            Build = build ?? throw new ArgumentNullException(nameof(build));
            Location = location ?? throw new ArgumentNullException(nameof(location));
            Log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public ITimeProvider Time { get; }
        public IWallClock Wall { get; }
        public IBuildIdentity Build { get; }
        public IPlaytestLogLocation Location { get; }
        public ILogService Log { get; }
    }

    /// <summary>
    /// Turns the facts the company's screens report into the playtest log's events (year-one UX §11 and the playtest sheet's table;
    /// S8 T7), and adds the ones nobody reports because it can see them itself: the session's start and end, the design desk opened
    /// and left (the screen that is up), a run of time (the Board's time run). It measures — seconds on a choice, the options the
    /// pointer went over, whether the desk was opened soon after a refusal or a cue — and judges nothing: what counts as a hesitation
    /// is decided afterwards, from the numbers. Every line carries the wall-clock time, the game's date and the screen.
    /// </summary>
    public sealed class PlaytestRecorder : ITickable, IDisposable, IDecisionFacts, IDeskFacts, IPromptFacts, IFlightWatchFacts, IRecordFacts, INoteFacts
    {
        static readonly string[] ScreenNames = { "board", "design", "watch", "record", "jobs" };
        static readonly string[] KindNames = { "sign", "proposal", "prove", "build", "manifest order", "question", "go" };
        static readonly string[] DeskViaNames = { "unknown", "key", "tab", "job_card", "result_card" };
        static readonly string[] OfferViaNames = { "start", "stop", "card", "manifest" };

        sealed class OpenDecision
        {
            public double Since;
            public string LastHovered = string.Empty;
            public int PointerMoves;
            public readonly List<string> Hovered = new List<string>();
        }

        readonly IPlaytestLog _log;
        readonly PlaytestCompany _company;
        readonly PlaytestSession _session;
        readonly PlaytestSettings _settings;
        readonly Dictionary<string, OpenDecision> _decisions = new Dictionary<string, OpenDecision>(StringComparer.Ordinal);
        readonly Dictionary<int, int> _firstIndexes = new Dictionary<int, int>();
        bool _started, _ended, _running, _deskOpen, _deskPrompted, _deskBuilt, _recordShown, _continueAsked, _proposalTuned;
        CompanyScreen _screen;
        DeskVia _deskVia, _nextDeskVia;
        double _startedAt, _runSince, _deskSince, _promptedAt = double.NegativeInfinity, _yearEndShownAt = double.NaN;
        int _timeVersion = -1, _runFromDay, _deskProveRuns, _firstsOffered, _firstsWatched;
        string _proposal = string.Empty;

        public PlaytestRecorder(IPlaytestLog log, PlaytestCompany company, PlaytestSession session, PlaytestSettings settings)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _company = company ?? throw new ArgumentNullException(nameof(company));
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        double Now => _session.Time.RealtimeSinceStartup;

        // ------------------------------------------------------------------ what it sees itself

        public void Tick()
        {
            if (!_company.Screens.Ready || _company.State.Current == null || _ended)
            {
                return;
            }

            if (!_started)
            {
                Start();
            }

            CompanyScreen screen = _company.Screens.Screen;
            if (screen != _screen)
            {
                Left(_screen);
                _screen = screen;
                Entered(screen);
            }

            ITimeRunReader time = _company.Time;
            if (time.Version != _timeVersion)
            {
                _timeVersion = time.Version;
                if (time.Running && !_running)
                {
                    _running = true;
                    _runSince = Now;
                    _runFromDay = time.FromDay;
                }
                else if (!time.Running && _running)
                {
                    _running = false;
                    Write(Event("run").With("from_date", Date(_runFromDay)).With("to_date", Date(Today())).With("seconds", Now - _runSince)
                        .With("skipped", time.StoppedByPlayer));
                }
            }
        }

        void Start()
        {
            _started = true;
            _startedAt = Now;
            _screen = _company.Screens.Screen;
            CompanyState state = _company.State.Current;
            string location = _session.Location.Location;
            _session.Log.Info(nameof(PlaytestRecorder), location.Length > 0 ? "Playtest log: " + location : "Playtest log: off.");
            Write(Event("session_start").With("company", state.Identity.Name).With("seed", state.Seed).With("build", _session.Build.Build));
            Entered(_screen);
        }

        void Entered(CompanyScreen screen)
        {
            if (screen == CompanyScreen.Design)
            {
                _deskOpen = true;
                _deskSince = Now;
                _deskVia = _nextDeskVia;
                // Prompted (UX §11): pointed there by a card's own button, or soon after a refusal or a cue.
                _deskPrompted = _deskVia == DeskVia.JobCard || _deskVia == DeskVia.ResultCard || Now - _promptedAt <= _settings.PromptedWindowSeconds;
                _deskProveRuns = 0;
                _deskBuilt = false;
            }
            else if (screen == CompanyScreen.Record)
            {
                _recordShown = true;
                if (double.IsNaN(_yearEndShownAt) && _company.State.Current.IsOver())
                {
                    _yearEndShownAt = Now;
                }
            }

            _nextDeskVia = DeskVia.Unknown;
        }

        void Left(CompanyScreen screen)
        {
            if (screen == CompanyScreen.Design && _deskOpen)
            {
                CloseDesk();
            }
        }

        void CloseDesk()
        {
            _deskOpen = false;
            ResolveProposal();
            Write(Event("desk_open").With("prompted", _deskPrompted).With("via", DeskViaNames[(int)_deskVia]).With("seconds", Now - _deskSince)
                .With("prove_runs", (long)_deskProveRuns).With("built", _deskBuilt));
        }

        public void Dispose()
        {
            if (!_started || _ended)
            {
                return;
            }

            try
            {
                if (_deskOpen)
                {
                    CloseDesk();
                }

                if (!double.IsNaN(_yearEndShownAt) && !_continueAsked)
                {
                    // The year's end was on screen and the button was not pressed: said, so that silence is not read as "not reached".
                    Write(Event("continue_year_two").With("clicked", false).With("seconds_after_year_end", Now - _yearEndShownAt));
                }

                // (Its game_date is the line's own, like every event's.)
                Write(Event("session_end").With("record_shown", _recordShown).With("seconds_total", Now - _startedAt)
                    .With("first_flights_offered", (long)_firstsOffered).With("first_flights_watched", (long)_firstsWatched));
            }
            catch (Exception exception)
            {
                // The scope is going (a quit, a scene change): the log's last lines must not stop it.
                _session.Log.Warning(nameof(PlaytestRecorder), "The playtest session's end could not be written: " + exception.Message);
            }

            _ended = true;
        }

        // ------------------------------------------------------------------ choices

        public void Presented(string decisionId, DecisionKind kind, IReadOnlyList<string> options)
        {
            if (string.IsNullOrEmpty(decisionId) || _decisions.ContainsKey(decisionId))
            {
                return;
            }

            _decisions[decisionId] = new OpenDecision { Since = Now };
            Write(Event("decision_presented").With("decision_id", decisionId).With("kind", KindNames[(int)kind]).With("options", options));
        }

        public void Hovered(string decisionId, string option)
        {
            if (decisionId == null || option == null || !_decisions.TryGetValue(decisionId, out OpenDecision open) || open.LastHovered == option)
            {
                return;
            }

            // A move is the pointer arriving on an option from anywhere else: the first arrival counts, staying does not.
            open.LastHovered = option;
            open.PointerMoves++;
            if (!open.Hovered.Contains(option))
            {
                open.Hovered.Add(option);
            }
        }

        public void Made(string decisionId, string choice)
        {
            if (string.IsNullOrEmpty(decisionId))
            {
                return;
            }

            if (!_decisions.TryGetValue(decisionId, out OpenDecision open))
            {
                // Chosen without having been put on screen (a key, a scripted run): no time on it, nothing hovered.
                open = new OpenDecision { Since = Now };
            }

            Write(Event("decision_made").With("decision_id", decisionId).With("choice", choice).With("seconds", Now - open.Since)
                .With("options_hovered", (long)open.Hovered.Count).With("pointer_moves", (long)open.PointerMoves));
            if (_decisions.ContainsKey(decisionId))
            {
                // Still on screen: what follows is timed from this choice.
                _decisions[decisionId] = new OpenDecision { Since = Now };
            }
        }

        public void Withdrawn(string decisionId)
        {
            if (decisionId == null || !_decisions.TryGetValue(decisionId, out OpenDecision open))
            {
                return;
            }

            _decisions.Remove(decisionId);
            if (open.Hovered.Count > 0)
            {
                // Looked at and left: a choice not made is still time spent on it.
                Write(Event("decision_made").With("decision_id", decisionId).With("choice", "none").With("seconds", Now - open.Since)
                    .With("options_hovered", (long)open.Hovered.Count).With("pointer_moves", (long)open.PointerMoves));
            }
        }

        // ------------------------------------------------------------------ the desk, cues, refusals

        public void OpeningVia(DeskVia via) => _nextDeskVia = via;

        public void ProposalChosen(string tag)
        {
            ResolveProposal();
            _proposal = tag ?? string.Empty;
            _proposalTuned = false;
        }

        public void SheetTuned()
        {
            if (_proposal.Length > 0)
            {
                _proposalTuned = true;
            }
        }

        public void ProveRun()
        {
            _deskProveRuns++;
            ResolveProposal();
        }

        public void Built()
        {
            _deskBuilt = true;
            ResolveProposal();
        }

        /// <summary>A proposal chosen is logged once it is known whether it was tuned: at the next proposal, a Prove, a Build, or the desk left.</summary>
        void ResolveProposal()
        {
            if (_proposal.Length == 0)
            {
                return;
            }

            Write(Event("proposal").With("tag", _proposal).With("tuned_after", _proposalTuned));
            _proposal = string.Empty;
            _proposalTuned = false;
        }

        public void CueShown(string cueId)
        {
            _promptedAt = Now;
            Write(Event("cue_shown").With("cue_id", cueId));
        }

        public void Refused(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            _promptedAt = Now;
            Write(Event("refusal").With("text", text));
        }

        // ------------------------------------------------------------------ first flights, the year's end, notes

        public void Offered(int flightNumber, int firstIndex, FlightOfferVia via)
        {
            _firstsOffered++;
            _firstIndexes[flightNumber] = firstIndex;
            Write(Event("flight_offer").With("flight_id", (long)flightNumber).With("first", true).With("first_index", (long)firstIndex).With("owner", "you")
                .With("via", OfferViaNames[(int)via]).With("forced", via == FlightOfferVia.Start));
        }

        public void Watched(int flightNumber, double secondsWatched, bool sawLiftOff, bool leftEarly)
        {
            // Watched: lift-off was seen. Skipped before it is the prototype's "later" (there is no coming back to a flight yet).
            if (sawLiftOff)
            {
                _firstsWatched++;
            }

            _firstIndexes.TryGetValue(flightNumber, out int firstIndex);
            Write(Event("watch").With("flight_id", (long)flightNumber).With("first_index", (long)firstIndex).With("choice", sawLiftOff ? "watch" : "later")
                .With("seconds_watched", secondsWatched).With("left_early", leftEarly));
        }

        public void ContinueAsked()
        {
            _continueAsked = true;
            Write(Event("continue_year_two").With("clicked", true).With("seconds_after_year_end", double.IsNaN(_yearEndShownAt) ? 0 : Now - _yearEndShownAt));
        }

        public void Note(string text)
        {
            if (!string.IsNullOrWhiteSpace(text))
            {
                Write(Event("note").With("text", text.Trim()));
            }
        }

        // ------------------------------------------------------------------ a line

        PlaytestEvent Event(string name) => new PlaytestEvent(name, _session.Wall.UtcNow, Date(Today()), ScreenNames[(int)_company.Screens.Screen]);

        void Write(PlaytestEvent playtestEvent)
        {
            if (_ended)
            {
                return;
            }

            if (!_started)
            {
                // A fact reported before the first frame (the opening flight is offered as the year starts): the session starts with it.
                if (_company.State.Current == null)
                {
                    return;
                }

                Start();
            }

            _log.Write(playtestEvent);
        }

        int Today() => _company.State.Current == null ? 0 : _company.Calendar.Today(_company.State.Current);

        string Date(int dayOfYear)
        {
            _company.Calendar.ToDate(dayOfYear, out int month, out int day);
            return _company.Calendar.Year.ToString("0000", CultureInfo.InvariantCulture) + "-" + (month + 1).ToString("00", CultureInfo.InvariantCulture) + "-" +
                   day.ToString("00", CultureInfo.InvariantCulture);
        }
    }
}

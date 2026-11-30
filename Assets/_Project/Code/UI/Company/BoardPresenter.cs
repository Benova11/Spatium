using System;
using System.Collections.Generic;
using Spatium.Company.Commands;
using Spatium.Company.Definitions;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Gameplay.Company;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Proving;
using Spatium.Gameplay.Company.Session;
using Spatium.Services.Input;
using Spatium.UI.Formatting;
using VContainer.Unity;

namespace Spatium.UI.Company
{
    /// <summary>
    /// Fills the Board from the company's read models (year-one UX §2; S8 T3) and turns its keys and buttons into commands. The read
    /// models are read again only when the company changed (<see cref="ICompanyRevision"/>), the halt on screen moved or another screen
    /// came up — never every frame; the proof line follows the proof's own stream, which costs nothing to read. Words are
    /// <see cref="BoardText"/>'s. Unsubscribes with the scope.
    /// </summary>
    public sealed class BoardPresenter : ITickable, IDisposable, IBoardCommands
    {
        /// <summary>The calendar strip's span, days (UX §2.6), its ticks, and the Manifest rows and wire items the thin Board shows.</summary>
        const int CalendarDays = 60, TickDays = 10, ManifestRows = 5;

        readonly BoardView _view;
        readonly BoardReaders _readers;
        readonly BoardLive _live;
        readonly BoardActions _actions;
        readonly ICompanyInput _input;
        readonly HashSet<string> _declined = new HashSet<string>(StringComparer.Ordinal);
        readonly List<ManifestRowView> _manifest = new List<ManifestRowView>();
        readonly Dictionary<string, string> _designs = new Dictionary<string, string>(StringComparer.Ordinal);
        bool _bound;
        int _revision = -1, _shown = -1;
        CompanyScreen _screen;
        ProofActivity _activity;
        string _refusal = string.Empty;

        public BoardPresenter(BoardView view, BoardReaders readers, BoardLive live, BoardActions actions, ICompanyInput input)
        {
            _view = view;
            _readers = readers;
            _live = live;
            _actions = actions;
            _input = input;
        }

        public void Tick()
        {
            if (!_bound && !Bind())
            {
                return;
            }

            if (!_live.Screens.Ready)
            {
                return;
            }

            // A key belongs to the screen that was already up when it was pressed: on the frame a screen changes, the presenter that
            // ticks second must not act on the key that changed it (Esc on the desk is not also Esc on the Board).
            CompanyScreen screen = _live.Screens.Screen;
            CompanyInputFrame keys = _input.Read();
            if (screen == _screen)
            {
                Keys(keys);
                screen = _live.Screens.Screen;
            }

            if (_live.Revision.Revision != _revision || _live.Run.EventsShown != _shown || screen != _screen)
            {
                _revision = _live.Revision.Revision;
                _shown = _live.Run.EventsShown;
                _screen = screen;
                Refresh();
            }

            ProofActivity activity = _live.Proofs.Current;
            if (!ReferenceEquals(activity, _activity))
            {
                _activity = activity;
                ShowProof();
            }
        }

        bool Bind()
        {
            if (!_view.TryBind())
            {
                return false;
            }

            _bound = true;
            _view.SetLabels(BoardText.TabBoard, BoardText.TabDesign, BoardText.TabRecord, BoardText.TabMenu, BoardText.Manifest, BoardText.Jobs, BoardText.Questions,
                BoardText.NewsWire, BoardText.Next, BoardText.Run);
            _view.SetButtonLabels(BoardText.GoForLaunch, BoardText.TakeTheJob, BoardText.Decline);
            _view.SetScreen(0, string.Empty, string.Empty);
            _view.SetRefusal(string.Empty);
            _view.SetProof(string.Empty);
            _view.RunClicked += Run;
            _view.TabClicked += OnTab;
            _view.GoClicked += Go;
            _view.SignClicked += Sign;
            _view.DeclineClicked += OnDecline;
            _view.AnswerClicked += OnAnswer;
            return true;
        }

        public void Dispose()
        {
            if (!_bound)
            {
                return;
            }

            _view.RunClicked -= Run;
            _view.TabClicked -= OnTab;
            _view.GoClicked -= Go;
            _view.SignClicked -= Sign;
            _view.DeclineClicked -= OnDecline;
            _view.AnswerClicked -= OnAnswer;
        }

        void Keys(CompanyInputFrame keys)
        {
            if (_live.Screens.Screen == CompanyScreen.Design)
            {
                // The design desk has its own keys (DesignDeskPresenter).
                return;
            }

            if (_live.Screens.Screen != CompanyScreen.Board)
            {
                // A placeholder's only way is back.
                if (keys.Board || keys.Back || keys.Run)
                {
                    _actions.Flow.Go(CompanyScreen.Board);
                }

                return;
            }

            if (keys.Run) Run();
            if (keys.Design) _actions.Flow.Go(CompanyScreen.Design);
            if (keys.Record) _actions.Flow.Go(CompanyScreen.Record);
            if (keys.Watch) _actions.Flow.Go(CompanyScreen.Watch);
            if (keys.Back) _actions.Exit.ToMenu();
        }

        void OnTab(int tab)
        {
            if (tab == 3)
            {
                _actions.Exit.ToMenu();
                return;
            }

            _actions.Flow.Go(tab == 1 ? CompanyScreen.Design : tab == 2 ? CompanyScreen.Record : CompanyScreen.Board);
        }

        public void Run()
        {
            if (_report.Count > 0)
            {
                // A flight's result is a stop of its own: Enter reads past it before anything else moves.
                _report.Clear();
                _revision = -1;
                return;
            }

            RunResult result = _actions.Commands.Run();
            Refused(result.Reasons);
            // The year's end opens the Record on its own (UX §6) once its last halt has been read.
            if (!_live.Run.Current.Waits && _readers.Overview.Company().Outcome != CompanyOutcome.Running)
            {
                _actions.Flow.Go(CompanyScreen.Record);
            }
        }

        public void Sign(string jobId) => Refused(_actions.Commands.Do(new SignJob(jobId)).Reasons);

        /// <summary>
        /// The go: the flight is resolved at once (no scene yet; S8 T6 watches it) and what it raised — delivered or lost, the money, a
        /// first — is shown as a stop, whether or not the model would halt a run for it (a success does not, by its table).
        /// </summary>
        public void Go(string manifestEntryId)
        {
            int before = _readers.Events.EventsAfter(0).Count;
            CommandResult result = _actions.Commands.Do(new GoForLaunch(manifestEntryId));
            Refused(result.Reasons);
            _report.Clear();
            if (result.Accepted)
            {
                foreach (CompanyEvent raised in _readers.Events.EventsAfter(before))
                {
                    _report.Add(raised.Text);
                }
            }
        }

        readonly List<string> _report = new List<string>();

        /// <summary>A job the player passes over leaves the Board for this sitting (the model has no decline: the job stays open to the rival's bid).</summary>
        void OnDecline(string jobId)
        {
            _declined.Add(jobId);
            _revision = -1;
        }

        void OnAnswer(string questionId, int answer)
        {
            foreach (QuestionView question in _readers.Events.Questions())
            {
                if (question.Id == questionId && answer >= 0 && answer < question.Options.Count)
                {
                    Refused(_actions.Commands.Do(new AnswerQuestion(questionId, question.Options[answer])).Reasons);
                    return;
                }
            }
        }

        void Refused(IReadOnlyList<string> reasons)
        {
            _refusal = reasons.Count > 0 ? string.Join(" ", reasons) : string.Empty;
            _view.SetRefusal(_refusal);
        }

        void Refresh()
        {
            ICompanyFormatter calendar = _readers.Names.Format;
            CompanyView company = _readers.Overview.Company();
            FactoryAndPadView factory = _readers.Factory.FactoryAndPad();
            int today = company.Today;
            _view.SetTopBar(company.Name.ToUpperInvariant(), BoardText.Cash + " " + calendar.Money(company.CashM),
                BoardText.Net + " " + BoardText.NetAMonth(calendar, company.NetMPerMonth),
                BoardText.Rockets + " " + BoardText.RocketsLine(calendar, factory), BoardText.Pad + " " + BoardText.PadLine(calendar, factory, today),
                calendar.IsoDate(today));

            ShowHalt(company, calendar);
            ShowQuestions(calendar);
            _manifest.Clear();
            foreach (ManifestRowView row in _readers.Manifest.Rows())
            {
                if (_manifest.Count < ManifestRows)
                {
                    _manifest.Add(row);
                }
            }

            _designs.Clear();
            foreach (DesignView design in _readers.Names.Desk.Designs())
            {
                _designs[design.Id] = design.Name;
            }

            ShowJobs(company, calendar, today);
            IReadOnlyList<NewsView> news = _readers.Events.News();
            _view.SetNews(news.Count > 0 ? BoardText.News(calendar, news[news.Count - 1], company.RivalShortName) : BoardText.NoNews);
            ShowCalendar(calendar, today, company);
            ShowScreen(company);
            ShowProof();
        }

        void ShowHalt(CompanyView company, ICompanyFormatter calendar)
        {
            if (_report.Count > 0)
            {
                _view.SetHalt(BoardText.FlightResult, _report, BoardText.HaltHint, true);
                return;
            }

            StopHalt halt = _live.Run.Current;
            var lines = new List<string>();
            if (!halt.Waits)
            {
                lines.Add(company.Outcome == CompanyOutcome.Running ? BoardText.RunHint : BoardText.YearOverHint);
                _view.SetHalt(string.Empty, lines, string.Empty, false);
                return;
            }

            foreach (CompanyEvent e in halt.Events)
            {
                lines.Add(e.Text);
            }

            _view.SetHalt(BoardText.HaltTitle(calendar, halt.DayOfYear, halt.Events.Count), lines, BoardText.HaltHint, true);
        }

        void ShowQuestions(ICompanyFormatter calendar)
        {
            var cards = new List<QuestionCard>();
            foreach (QuestionView question in _readers.Events.Questions())
            {
                var answers = new List<string>(question.Options.Count);
                foreach (QuestionAnswer answer in question.Options)
                {
                    answers.Add(BoardText.Answer(answer));
                }

                cards.Add(new QuestionCard(question.Id, BoardText.Question(calendar, question,
                    string.IsNullOrEmpty(question.EngineId) ? string.Empty : _readers.Names.Engine(question.EngineId),
                    string.IsNullOrEmpty(question.JobId) ? string.Empty : _readers.Names.Job(question.JobId)), answers));
            }

            _view.SetQuestions(cards);
        }

        /// <summary>From the rows read at the last refresh: the proof's stream re-words them without asking the read models again.</summary>
        void ShowManifest()
        {
            ICompanyFormatter calendar = _readers.Names.Format;
            ProofActivity activity = _live.Proofs.Current;
            var lines = new List<ManifestLine>(_manifest.Count);
            foreach (ManifestRowView row in _manifest)
            {
                // A flight that has its go offered is proven already: a proof under way for the same rocket is a draft's on the desk.
                bool proving = !row.CanFlyNow && activity.Running && activity.DesignId == row.DesignId && activity.DestinationId == row.DestinationId;
                string status = row.FirstFlight
                    ? BoardText.FirstFlight + " · " + (proving ? BoardText.Proving(calendar, activity) : row.CanFlyNow ? BoardText.FlightWaitsForGo : First(row.Reasons))
                    : BoardText.RouteFlight + (row.Hold == ManifestHold.Held ? " · " + BoardText.Held : string.Empty) +
                      (row.CanFlyNow || row.Reasons.Count == 0 ? string.Empty : " · " + First(row.Reasons));
                lines.Add(new ManifestLine(row.EntryId, BoardText.ManifestRow(calendar, row, _readers.Names.Destination(row.DestinationId)), status, row.FirstFlight,
                    row.FirstFlight && row.CanFlyNow));
            }

            _view.SetManifest(lines, BoardText.NoFlights);
        }

        static string First(IReadOnlyList<string> reasons) => reasons.Count > 0 ? reasons[0] : string.Empty;

        void ShowJobs(CompanyView company, ICompanyFormatter calendar, int today)
        {
            var cards = new List<JobCard>();
            foreach (JobView job in _readers.Jobs.Jobs())
            {
                bool signed = job.Status == JobStatus.Signed;
                if (!signed && (job.Status != JobStatus.Open || _declined.Contains(job.Id)))
                {
                    continue;
                }

                var lines = new List<string> { BoardText.JobCustomer(job), BoardText.JobPayload(calendar, job), BoardText.JobTerms(calendar, job) };
                if (signed)
                {
                    lines.Add(BoardText.Signed + " · " + BoardText.SignedOn(job));
                }

                FitTone tone = job.Fit.State == FitState.Fits ? FitTone.Fits : job.Fit.State == FitState.Marginal ? FitTone.Marginal : FitTone.Short;
                cards.Add(new JobCard(job.Id, BoardText.JobHeading(job), job.Title, lines, signed ? string.Empty : BoardText.RivalBid(calendar, job, company.RivalShortName, today),
                    BoardText.Fit(calendar, job.Fit), tone, signed));
            }

            _view.SetJobs(cards, BoardText.NoJobs);
        }

        void ShowCalendar(ICompanyFormatter calendar, int today, CompanyView company)
        {
            var marks = new List<CalendarMark>();
            for (int day = today + TickDays; day <= today + CalendarDays && day <= company.YearEndDay; day += TickDays)
            {
                marks.Add(new CalendarMark((day - today) / (float)CalendarDays, calendar.Date(day), CalendarMarkKind.Tick));
            }

            TimelineMarker next = null;
            foreach (TimelineMarker marker in _readers.Timeline.Markers(today, today + CalendarDays))
            {
                if (marker.Day < today)
                {
                    continue;
                }

                // What is next is still to come: a flight already flown today is on the strip, not in the chip.
                next = marker.Kind != TimelineMarkerKind.FlightFlown && (next == null || marker.Day < next.Day) ? marker : next;
                marks.Add(new CalendarMark((marker.Day - today) / (float)CalendarDays, marker.Label,
                    marker.Kind == TimelineMarkerKind.Deadline ? CalendarMarkKind.Due : marker.Owner == Party.Rival ? CalendarMarkKind.Rival : CalendarMarkKind.Yours));
            }

            _view.SetCalendar(marks);
            _view.SetNext(next != null ? BoardText.NextLine(calendar, next, today, company.RivalShortName) : BoardText.RunningToNextStop);
        }

        void ShowScreen(CompanyView company)
        {
            if (_screen == CompanyScreen.Board)
            {
                _view.SetScreen(0, string.Empty, string.Empty);
                return;
            }

            if (_screen == CompanyScreen.Design)
            {
                // The design desk is its own view over the Board's body; the top bar stays (UX §1.1).
                _view.SetScreen(1, string.Empty, string.Empty);
                return;
            }

            string body = _screen == CompanyScreen.Record
                ? BoardText.RecordBody(_readers.Names.Format, _readers.Names.Record.Summary(), company.Outcome) + " " + BoardText.PlaceholderBody
                : BoardText.PlaceholderBody;
            _view.SetScreen(_screen == CompanyScreen.Record ? 2 : -1, BoardText.PlaceholderTitle(_screen), body);
        }

        void ShowProof()
        {
            ProofActivity activity = _live.Proofs.Current;
            if (!_live.Screens.Ready || !activity.Running)
            {
                _view.SetProof(string.Empty);
            }
            else
            {
                if (!_designs.TryGetValue(activity.DesignId, out string design))
                {
                    design = activity.DesignId;
                }

                // The block is the proof's own: a draft on the desk is proven as the design's next block, not the one built.
                design += " Block " + _readers.Names.Format.Count(activity.Block);
                _view.SetProof(BoardText.ProofLine(_readers.Names.Format, activity, design, _readers.Names.Destination(activity.DestinationId)));
            }

            ShowManifest();
        }
    }
}

using System;
using System.Collections.Generic;
using Spatium.Company.Commands;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Gameplay.Company.Board;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Playtest;
using Spatium.Gameplay.Company.Proving;
using Spatium.Services.Input;
using Spatium.UI.Formatting;
using VContainer.Unity;

namespace Spatium.UI.Company
{
    /// <summary>
    /// Fills the Board from the company's read models (year-one UX §2; S8 T3, T4) and turns its keys and clicks into intents: the top
    /// bar, the map and the selected asset's card, the stop on screen, the questions, the notifications, the news wire, the calendar
    /// strip and time as it runs. The read models are read again only when the company changed (<see cref="ICompanyRevision"/>), the
    /// halt on screen moved, a run of time started or ended, or another screen came up — never every frame, and only for what shows:
    /// nothing while a flight is watched, the top bar alone under the other screens. While time runs a frame costs a date compared and
    /// the strip's transform set. It holds no rule: Enter is <see cref="ITimeRun"/>'s, the numbers the read models', the words
    /// <see cref="BoardText"/>'s. The news wire and the map with its card are worded by its panels (<see cref="BoardPanels"/>); the jobs
    /// and the Manifest are <see cref="JobsPresenter"/>'s, wherever they show.
    /// </summary>
    public sealed class BoardPresenter : ITickable, IDisposable, IBoardCommands
    {
        readonly IBoardView _view;
        readonly BoardReaders _readers;
        readonly BoardLive _live;
        readonly BoardActions _actions;
        readonly ICompanyInput _input;
        readonly BoardPanels _panels;
        readonly BoardSettings _settings;
        readonly Dictionary<string, string> _designs = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly List<NoticeCard> _notices = new List<NoticeCard>();
        readonly List<CalendarMark> _marks = new List<CalendarMark>();
        bool _bound, _screenMoved = true;
        int _revision = -1, _shown = -1, _time = -1, _today, _dayShown = -1, _refusalSaid = -1;
        CompanyScreen _screen;
        ProofActivity _activity;
        TimelineMarker _next;
        string _rival = string.Empty;

        public BoardPresenter(IBoardView view, BoardReaders readers, BoardLive live, BoardActions actions, ICompanyInput input, BoardPanels panels,
            BoardSettings settings)
        {
            _view = view;
            _readers = readers;
            _live = live;
            _actions = actions;
            _input = input;
            _panels = panels;
            _settings = settings;
        }

        ICompanyFormatter F => _readers.Names.Format;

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
            if (screen == _screen && screen == CompanyScreen.Board)
            {
                Keys(keys);
                screen = _live.Screens.Screen;
            }

            if (screen != _screen)
            {
                // Time runs on the Board only: leaving it stops the run where the company's day is.
                _actions.Time.Stop();
                if (_screen == CompanyScreen.Board)
                {
                    _panels.Stops.Left();
                }

                if (screen == CompanyScreen.Jobs)
                {
                    // The opening cue is dismissed by doing what it names (UX §1.2).
                    _actions.Cues.DismissOpening();
                }

                _screen = screen;
                _screenMoved = true;
            }

            if (_screen == CompanyScreen.Watch)
            {
                // Hidden: no read model is read and nothing is worded until the Board shows again — the screen coming back fills it,
                // so whatever moved meanwhile (the watched flight's own result) is read then, once.
                if (_screenMoved)
                {
                    _screenMoved = false;
                    _view.SetShown(false);
                }

                return;
            }

            if (_screenMoved || _live.Revision.Revision != _revision || _live.Run.EventsShown != _shown || _live.Time.Version != _time)
            {
                _screenMoved = false;
                _revision = _live.Revision.Revision;
                _shown = _live.Run.EventsShown;
                _time = _live.Time.Version;
                Refresh();
            }

            ProofActivity activity = _live.Proofs.Current;
            if (!ReferenceEquals(activity, _activity))
            {
                _activity = activity;
                ShowProof();
            }

            if (_screen == CompanyScreen.Board)
            {
                ShowTimePassing();
                _panels.Wire.Tick(_view);
            }
        }

        bool Bind()
        {
            if (!_view.TryBind())
            {
                return false;
            }

            _bound = true;
            _rival = _readers.Names.RivalShortName;
            _view.SetLabels(new BoardLabels
            {
                TabBoard = BoardText.TabBoard, TabJobs = BoardText.TabJobs, TabDesign = BoardText.TabDesign, TabRecord = BoardText.TabRecord, TabMenu = BoardText.TabMenu,
                Questions = BoardText.Questions, News = BoardText.NewsWire, NewsPanel = BoardText.NewsPanel(F, _settings.NewsShown), Next = BoardText.Next,
                Now = BoardText.Now, LegendYours = BoardText.LegendYours, LegendRival = _rival, LegendScale = BoardText.LegendScale,
            });
            _view.SetMapLook((float)_settings.MapViewElevation, (float)_settings.MapSunOffset, (float)_settings.MapNearestEdge, (float)_settings.MapFurthestEdge);
            _view.SetScreen(0);
            _view.SetRefusal(string.Empty);
            _view.SetProof(string.Empty);
            _view.RunClicked += Run;
            _view.TabClicked += OnTab;
            _view.AnswerClicked += OnAnswer;
            _view.AssetPicked += Select;
            _view.NewsClicked += ToggleNews;
            _view.AnswerHovered += _panels.Stops.AnswerHovered;
            _view.CueClicked += OnCue;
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
            _view.AnswerClicked -= OnAnswer;
            _view.AssetPicked -= Select;
            _view.NewsClicked -= ToggleNews;
            _view.AnswerHovered -= _panels.Stops.AnswerHovered;
            _view.CueClicked -= OnCue;
        }

        // ------------------------------------------------------------------ keys and clicks

        void Keys(CompanyInputFrame keys)
        {
            if (keys.Run) Run();
            else if (keys.Stop) Space();
            else if (keys.Jobs) _actions.Flow.Go(CompanyScreen.Jobs);
            else if (keys.Design) ToDesk(DeskVia.Key);
            else if (keys.Record) _actions.Flow.Go(CompanyScreen.Record);
            else if (keys.Back) Back();
        }

        /// <summary>Esc backs out a layer at a time (UX §1.1): a run of time, the wire's panel, the card — and from the bare Board, the menu.</summary>
        void Back()
        {
            if (_live.Time.Running) StopRun();
            else if (_panels.Wire.Open) ToggleNews();
            else if (_panels.Map.Selected.Length > 0) Select(string.Empty);
            else _actions.Exit.ToMenu();
        }

        void OnTab(int tab)
        {
            if (tab == 4)
            {
                _actions.Exit.ToMenu();
                return;
            }

            if (tab == 2)
            {
                ToDesk(DeskVia.Tab);
                return;
            }

            _actions.Flow.Go(tab == 1 ? CompanyScreen.Jobs : tab == 3 ? CompanyScreen.Record : CompanyScreen.Board);
        }

        void ToDesk(DeskVia via)
        {
            _actions.Facts.Desk.OpeningVia(via);
            _actions.Flow.Go(CompanyScreen.Design);
        }

        void OnCue() => _actions.Flow.Go(CompanyScreen.Jobs);

        public void Run()
        {
            if (!_live.Time.Running && _panels.Stops.GoEntry.Length > 0)
            {
                // The stop on screen offers a first flight its go, and says Enter gives it (UX gate, must-fix 4).
                _panels.Stops.GoAnswered("go");
                Refused(_actions.Watch.Go(_panels.Stops.GoEntry, FlightOfferVia.Stop));
                return;
            }

            Press();
        }

        public void NotNow()
        {
            _panels.Stops.GoAnswered("not now");
            Press();
        }

        /// <summary>Space: stops time running; on a stop that offers a go, "not now" — on past it.</summary>
        void Space()
        {
            if (!_live.Time.Running && _panels.Stops.GoEntry.Length > 0) NotNow();
            else StopRun();
        }

        void Press()
        {
            if (!_live.Time.Running)
            {
                _panels.Wire.BeforeARun();
            }

            _actions.Time.Press();
        }

        void Refused(IReadOnlyList<string> reasons)
        {
            string text = reasons.Count > 0 ? string.Join(" ", reasons) : string.Empty;
            _view.SetRefusal(text);
            _actions.Facts.Prompts.Refused(text);
        }

        public void StopRun() => _actions.Time.Stop();

        public void Select(string assetKey) => _panels.Map.Select(_view, assetKey);

        public void ToggleNews() => _panels.Wire.Toggle(_view);

        void OnAnswer(string questionId, int answer)
        {
            foreach (QuestionView question in _readers.Events.Questions())
            {
                if (question.Id == questionId && answer >= 0 && answer < question.Options.Count)
                {
                    _panels.Stops.Answered(questionId, BoardText.Answer(question.Options[answer]));
                    Refused(_actions.Commands.Do(new AnswerQuestion(questionId, question.Options[answer])).Reasons);
                    return;
                }
            }
        }

        // ------------------------------------------------------------------ the Board, when something moved

        void Refresh()
        {
            CompanyView company = _readers.Overview.Company();
            FactoryAndPadView factory = _readers.Factory.FactoryAndPad();
            _today = company.Today;
            _view.SetShown(true);
            _view.SetScreen(_screen == CompanyScreen.Jobs ? 1 : _screen == CompanyScreen.Design ? 2 : _screen == CompanyScreen.Record ? 3 : 0);
            _view.SetTopBar(company.Name.ToUpperInvariant(), BoardText.Cash + " " + F.Money(company.CashM), BoardText.Net + " " + BoardText.NetAMonth(F, company.NetMPerMonth),
                BoardText.Rockets + " " + BoardText.RocketsLine(F, factory), BoardText.Pad + " " + BoardText.PadLine(F, factory, _today));
            if (!_live.Time.Running)
            {
                _dayShown = _today;
                _view.SetDate(F.IsoDate(_today));
            }

            _designs.Clear();
            foreach (DesignView design in _readers.Names.Desk.Designs())
            {
                _designs[design.Id] = design.Name;
            }

            _activity = _live.Proofs.Current;
            ShowProof();
            if (_screen != CompanyScreen.Board)
            {
                // Under another screen only the top bar shows (UX §1.1): the Board's body is read when the Board comes back.
                return;
            }

            // Why the last Enter moved nothing (an open question), until one does.
            IReadOnlyList<string> refusal = _live.Time.Refusal;
            string why = refusal.Count > 0 ? string.Join(" ", refusal) : string.Empty;
            _view.SetRefusal(why);
            if (why.Length > 0 && _refusalSaid != _live.Time.Version)
            {
                // Said once a press, however often the Board is filled while it stands.
                _refusalSaid = _live.Time.Version;
                _actions.Facts.Prompts.Refused(why);
            }

            _panels.Stops.ShowCue(_view, factory);
            _panels.Stops.ShowHalt(_view, company, _live.Time.Running);
            _panels.Stops.ShowQuestions(_view);
            ShowNotices(company);
            _panels.Wire.Show(_view);
            ShowCalendar(company);
            _panels.Map.Show(_view, _today, company.LaunchSite);
        }

        /// <summary>What happened in the last run of time without stopping it (UX §2.4): the newest few, newest on top.</summary>
        void ShowNotices(CompanyView company)
        {
            _notices.Clear();
            foreach (NoticeView notice in _readers.Events.Notices(_live.Time.EventsBefore, _settings.MostNotices))
            {
                _notices.Add(new NoticeCard(F.Count(notice.Number), notice.From == Party.Rival ? Tone.Rival : Tone.Yours,
                    BoardText.NoticeWho(F, notice, company.Name, company.Rival), notice.Text));
            }

            _view.SetNotices(_notices);
        }

        void ShowCalendar(CompanyView company)
        {
            ITimeRunReader time = _live.Time;
            int span = _settings.CalendarDays, tick = _settings.CalendarTickDays;
            // While a run is shown the strip is still behind the company's day: its marks reach back to the day on screen.
            int from = time.Running ? Math.Min(_today, (int)time.ShownDay) : _today;
            _marks.Clear();
            for (int day = _today - tick * ((_today - from) / tick); day <= _today + span && day <= company.YearEndDay; day += tick)
            {
                if (day != _today)
                {
                    _marks.Add(new CalendarMark("tick-" + F.Count(day), (day - _today) / (float)span, F.Date(day), CalendarMarkKind.Tick));
                }
            }

            _next = null;
            foreach (TimelineMarker marker in _readers.Timeline.Markers(from, _today + span))
            {
                // What is next is still to come: a flight already flown today is on the strip, not in the chip.
                _next = marker.Day >= _today && marker.Kind != TimelineMarkerKind.FlightFlown && (_next == null || marker.Day < _next.Day) ? marker : _next;
                _marks.Add(new CalendarMark(F.Count((int)marker.Kind) + ":" + marker.Subject + ":" + F.Count(marker.Day), (marker.Day - _today) / (float)span,
                    BoardText.MarkerName(marker, _rival),
                    marker.Kind == TimelineMarkerKind.Deadline ? CalendarMarkKind.Due : marker.Owner == Party.Rival ? CalendarMarkKind.Rival : CalendarMarkKind.Yours));
            }

            _view.SetCalendar(_marks);
            _view.SetCalendarShift(time.Running ? (float)((_today - time.ShownDay) / span) : 0f);
            _view.SetMapRunning(time.Running);
            if (company.Outcome != CompanyOutcome.Running && !time.Running)
            {
                _view.SetRun(BoardText.YearOver, BoardText.TheRecord, false);
                return;
            }

            _view.SetRun(time.Running ? BoardText.RunningTo(F, _next, _rival) : _next != null ? BoardText.NextLine(F, _next, _today, _rival) : BoardText.RunningToNextStop,
                time.Running ? BoardText.StopRun : _panels.Stops.GoEntry.Length > 0 ? BoardText.GoForLaunchEnter : BoardText.Run, time.Running);
        }

        /// <summary>A frame of time running (UX §2.6): the date when its day turns, and the strip slid to the day on screen. Nothing is read or built.</summary>
        void ShowTimePassing()
        {
            ITimeRunReader time = _live.Time;
            if (!time.Running)
            {
                return;
            }

            int day = (int)time.ShownDay;
            if (day != _dayShown)
            {
                _dayShown = day;
                _view.SetDate(F.IsoDate(day));
            }

            _view.SetCalendarShift((float)((_today - time.ShownDay) / _settings.CalendarDays));
        }

        void ShowProof()
        {
            ProofActivity activity = _live.Proofs.Current;
            if (!activity.Running)
            {
                _view.SetProof(string.Empty);
                return;
            }

            if (!_designs.TryGetValue(activity.DesignId, out string design))
            {
                design = activity.DesignId;
            }

            // The block is the proof's own: a draft on the desk is proven as the design's next block, not the one built.
            design += " Block " + F.Count(activity.Block);
            _view.SetProof(BoardText.ProofLine(F, activity, design, _readers.Names.Destination(activity.DestinationId)));
        }
    }
}

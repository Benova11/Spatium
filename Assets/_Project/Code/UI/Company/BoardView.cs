using System;
using System.Collections.Generic;
using Spatium.Gameplay.Company.Board;
using Spatium.UI.Elements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Company
{
    /// <summary>
    /// The company's Board (year-one UX §2; S8 T4): the top bar, the map with the selected asset's card, the notifications and the stop
    /// on screen at the left, the open jobs and the next flights at the right, the news wire and the calendar strip. Passive (rules
    /// §6): binds to <c>Board.uxml</c> once its tree is built, takes words from the presenters, raises the player's choices as events.
    /// Every list is kept by key (<see cref="KeyedRows{TRow}"/>): an event re-words what is there and builds only what is new.
    /// </summary>
    public sealed class BoardView : MonoBehaviour, IBoardView, IBoardListsView, INoteView, Spatium.UI.Settings.IDisplayPanel
    {
        /// <summary>Rows of words on each side of the calendar strip's line.</summary>
        const int CalendarLanes = 3;

        [SerializeField] UIDocument _document;

        VisualElement _screen, _halt, _questions, _card, _newsPanel, _news, _calendar, _cue, _note;
        Label _cueWho, _noteHint;
        Button _cueButton;
        TextField _noteField;
        KeyedRows<Label> _cueLines;
        Label _company, _cash, _net, _rockets, _pad, _date, _haltTitle, _haltHint, _refusal, _proof, _newsLine, _next, _cardTitle, _openJobsTitle, _flightsNone,
            _flightsTitle;
        Button _tabBoard, _tabJobs, _tabDesign, _tabRecord, _run, _openJobs;
        TonedLine _cardOwner, _rivalLine;
        BoardMapElement _map;
        CalendarStripElement _strip;
        KeyedRows<Label> _haltLines, _newsLines, _openJobLines;
        KeyedRows<QuestionElement> _questionRows;
        KeyedRows<NoticeElement> _notices;
        KeyedRows<ManifestRowElement> _flights;
        KeyedRows<FactRowElement> _cardRows;
        ScaledBox _scaled;
        readonly ManifestRowActions _flightActions = new ManifestRowActions();

        public event Action RunClicked;
        public event Action<int> TabClicked;
        public event Action<string, int> AnswerClicked;
        public event Action<string> AssetPicked;
        public event Action NewsClicked;
        public event Action<string> GoClicked;
        public event Action JobsClicked;
        public event Action<string, int> AnswerHovered;
        public event Action CueClicked;
        public event Action<string> NoteEntered;
        public event Action NoteCancelled;

        public bool TryBind()
        {
            if (_screen != null)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement : null;
            VisualElement screen = root?.Q("board-root");
            if (screen == null)
            {
                return false;
            }

            _company = root.Q<Label>("board-company");
            _cash = root.Q<Label>("board-cash");
            _net = root.Q<Label>("board-net");
            _rockets = root.Q<Label>("board-rockets");
            _pad = root.Q<Label>("board-pad");
            _date = root.Q<Label>("board-date");
            _halt = root.Q("board-halt");
            _haltTitle = root.Q<Label>("board-halt-title");
            _haltHint = root.Q<Label>("board-halt-hint");
            _questions = root.Q("board-questions");
            _refusal = root.Q<Label>("board-refusal");
            _proof = root.Q<Label>("board-proof");
            _news = root.Q("board-news");
            _newsLine = root.Q<Label>("board-news-line");
            _newsPanel = root.Q("board-news-panel");
            _calendar = root.Q("board-calendar");
            _next = root.Q<Label>("board-next-line");
            _run = root.Q<Button>("board-run");
            _card = root.Q("board-card");
            _cardTitle = root.Q<Label>("board-card-title");
            _openJobsTitle = root.Q<Label>("board-openjobs-title");
            _openJobs = root.Q<Button>("board-openjobs-open");
            _flightsTitle = root.Q<Label>("board-flights-title");
            _flightsNone = root.Q<Label>("board-flights-none");
            _tabBoard = root.Q<Button>("board-tab-board");
            _tabJobs = root.Q<Button>("board-tab-jobs");
            _tabDesign = root.Q<Button>("board-tab-design");
            _tabRecord = root.Q<Button>("board-tab-record");

            _map = new BoardMapElement();
            _map.Picked += key => AssetPicked?.Invoke(key);
            root.Q("board-map-slot").Add(_map);
            _strip = new CalendarStripElement(CalendarLanes, StripSides.RivalAbove);
            root.Q("board-strip").Add(_strip);
            _cardOwner = new TonedLine("board-card-owner");
            root.Q("board-card-owner-slot").Add(_cardOwner);
            _rivalLine = new TonedLine("board-legend-rival");
            root.Q("board-legend-rival-slot").Add(_rivalLine);

            _haltLines = new KeyedRows<Label>(root.Q("board-halt-lines"), () => RowParts.Line("board-line"));
            _newsLines = new KeyedRows<Label>(root.Q<ScrollView>("board-news-list").contentContainer, () => RowParts.Line("board-news-item"));
            _openJobLines = new KeyedRows<Label>(root.Q("board-openjobs-lines"), () => RowParts.Line("board-job-line"));
            _questionRows = new KeyedRows<QuestionElement>(root.Q("board-question-list"),
                () => new QuestionElement((id, answer) => AnswerClicked?.Invoke(id, answer), (id, answer) => AnswerHovered?.Invoke(id, answer)));
            _cue = root.Q("board-cue");
            _cueWho = root.Q<Label>("board-cue-who");
            _cueButton = root.Q<Button>("board-cue-button");
            _cueLines = new KeyedRows<Label>(root.Q("board-cue-lines"), () => RowParts.Line("board-line"));
            _cueButton.clicked += () => CueClicked?.Invoke();
            _notices = new KeyedRows<NoticeElement>(root.Q("board-notices"), () => new NoticeElement());
            _flightActions.Go = entry => GoClicked?.Invoke(entry);
            _flights = new KeyedRows<ManifestRowElement>(root.Q("board-flights-list"), () => new ManifestRowElement(_flightActions));
            _cardRows = new KeyedRows<FactRowElement>(root.Q("board-card-rows"), () => new FactRowElement());

            _tabBoard.clicked += () => TabClicked?.Invoke(0);
            _tabJobs.clicked += () => TabClicked?.Invoke(1);
            _tabDesign.clicked += () => TabClicked?.Invoke(2);
            _tabRecord.clicked += () => TabClicked?.Invoke(3);
            root.Q<Button>("board-tab-menu").clicked += () => TabClicked?.Invoke(4);
            _run.clicked += () => RunClicked?.Invoke();
            _openJobs.clicked += () => JobsClicked?.Invoke();
            _news.RegisterCallback<ClickEvent>(_ => NewsClicked?.Invoke());
            KeyboardSafety.ButtonsNonFocusable(root);
            _screen = screen;
            ClearCard();
            SetCue(string.Empty, Array.Empty<KeyedLine>(), string.Empty);
            return true;
        }

        public void SetCue(string who, IReadOnlyList<KeyedLine> lines, string button)
        {
            RowParts.Show(_cue, !string.IsNullOrEmpty(who));
            _cueWho.text = who;
            _cueButton.text = button;
            SetKeyed(_cueLines, lines);
        }

        // ------------------------------------------------------------------ the playtest note's line (over every company screen)

        public bool TryBindNote()
        {
            if (_note != null)
            {
                return true;
            }

            VisualElement note = _document != null ? _document.rootVisualElement?.Q("note-root") : null;
            if (note == null)
            {
                return false;
            }

            _noteHint = note.Q<Label>("note-hint");
            _noteField = note.Q<TextField>("note-field");
            // Before the field's own handling: Enter gives the line, Esc gives it up, and neither goes further.
            _noteField.RegisterCallback<KeyDownEvent>(OnNoteKey, TrickleDown.TrickleDown);
            _note = note;
            return true;
        }

        void OnNoteKey(KeyDownEvent e)
        {
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            {
                e.StopPropagation();
                NoteEntered?.Invoke(_noteField.value);
            }
            else if (e.keyCode == KeyCode.Escape)
            {
                e.StopPropagation();
                NoteCancelled?.Invoke();
            }
        }

        public void ShowNote(string hint)
        {
            _noteHint.text = hint;
            _noteField.SetValueWithoutNotify(string.Empty);
            RowParts.Show(_note, true);
            // Once it is laid out: the keyboard is the line's.
            _noteField.schedule.Execute(() => _noteField.Focus());
        }

        public void HideNote()
        {
            _noteField.Blur();
            RowParts.Show(_note, false);
        }

        public void SetNoteText(string text) => _noteField.SetValueWithoutNotify(text ?? string.Empty);

        public void SetLabels(BoardLabels labels)
        {
            _tabBoard.text = labels.TabBoard;
            _tabJobs.text = labels.TabJobs;
            _tabDesign.text = labels.TabDesign;
            _tabRecord.text = labels.TabRecord;
            _screen.Q<Button>("board-tab-menu").text = labels.TabMenu;
            _screen.Q<Label>("board-questions-title").text = labels.Questions;
            _screen.Q<Label>("board-news-title").text = labels.News;
            _screen.Q<Label>("board-news-panel-title").text = labels.NewsPanel;
            _screen.Q<Label>("board-next-title").text = labels.Next;
            _screen.Q<Label>("board-now").text = labels.Now;
            _screen.Q<Label>("board-legend-yours").text = labels.LegendYours;
            _screen.Q<Label>("board-legend-theirs").text = labels.LegendRival;
            _screen.Q<Label>("board-legend-scale").text = labels.LegendScale;
        }

        public void SetMapLook(float viewElevation, float sunOffset, float nearestEdge, float furthestEdge) =>
            _map.SetLook(viewElevation, sunOffset, nearestEdge, furthestEdge);

        public void SetTopBar(string company, string cash, string net, string rockets, string pad)
        {
            _company.text = company;
            _cash.text = cash;
            _net.text = net;
            _rockets.text = rockets;
            _pad.text = pad;
        }

        public void SetDate(string date) => _date.text = date;

        public void SetHalt(string title, IReadOnlyList<KeyedLine> lines, string hint, bool waits)
        {
            _haltTitle.text = title;
            RowParts.Show(_haltTitle, !string.IsNullOrEmpty(title));
            SetKeyed(_haltLines, lines);
            _haltHint.text = hint;
            RowParts.Show(_haltHint, !string.IsNullOrEmpty(hint));
            _halt.EnableInClassList("board-halt--quiet", !waits);
        }

        static void SetKeyed(KeyedRows<Label> rows, IReadOnlyList<KeyedLine> lines)
        {
            rows.Begin();
            for (int i = 0; i < lines.Count; i++)
            {
                rows.Row(lines[i].Key).text = lines[i].Text;
            }

            rows.End();
        }

        public void SetQuestions(IReadOnlyList<QuestionCard> questions)
        {
            _questions.EnableInClassList("board-questions--none", questions.Count == 0);
            _questionRows.Begin();
            for (int q = 0; q < questions.Count; q++)
            {
                _questionRows.Row(questions[q].QuestionId).Set(questions[q]);
            }

            _questionRows.End();
        }

        public void SetRefusal(string text)
        {
            _refusal.text = text;
            RowParts.Show(_refusal, !string.IsNullOrEmpty(text));
        }

        public void SetNotices(IReadOnlyList<NoticeCard> notices)
        {
            _notices.Begin();
            for (int i = 0; i < notices.Count; i++)
            {
                _notices.Row(notices[i].Key).Set(notices[i]);
            }

            _notices.End();
        }

        public void SetProof(string text)
        {
            _proof.text = text;
            RowParts.Show(_proof, !string.IsNullOrEmpty(text));
        }

        public void SetNews(string line) => _newsLine.text = line;

        public void SetNewsPanel(IReadOnlyList<KeyedLine> lines, bool shown)
        {
            _newsPanel.EnableInClassList("board-news-panel--none", !shown);
            if (shown)
            {
                SetKeyed(_newsLines, lines);
            }
        }

        public void SetRun(string next, string button, bool running)
        {
            _next.text = next;
            _run.text = button;
            _calendar.EnableInClassList("board-calendar--running", running);
        }

        public void SetCalendar(IReadOnlyList<CalendarMark> marks) => _strip.Set(marks);

        public void SetCalendarShift(float fraction) => _strip.SetShift(fraction);

        public void SetMap(BoardMapView map, IReadOnlyList<string> names, string siteName, string rivalLine)
        {
            _map.Set(map, names, siteName);
            _rivalLine.Set(rivalLine, Tone.Rival);
        }

        public void SetMapRunning(bool running) => _map.SetRunning(running);

        public void ClearCard()
        {
            _map.SetSelected(string.Empty);
            RowParts.Show(_card, false);
        }

        public void SetCard(string selectedKey, AssetCard card)
        {
            _map.SetSelected(selectedKey);
            RowParts.Show(_card, true);
            _cardTitle.text = card.Title;
            _cardOwner.Set(card.Owner, card.Tone);
            _cardRows.Begin();
            for (int i = 0; i < card.Rows.Count; i++)
            {
                _cardRows.Row(card.Rows[i].Name).Set(card.Rows[i]);
            }

            _cardRows.End();
        }

        public void SetScreen(int tab)
        {
            _tabBoard.EnableInClassList("board-tab--on", tab == 0);
            _tabJobs.EnableInClassList("board-tab--on", tab == 1);
            _tabDesign.EnableInClassList("board-tab--on", tab == 2);
            _tabRecord.EnableInClassList("board-tab--on", tab == 3);
        }

        public void SetShown(bool shown) => RowParts.Show(_screen, shown);

        // ------------------------------------------------------------------ the short lists (the Jobs presenter's)

        public void SetListLabels(string flights, string go, string openJobs)
        {
            _flightsTitle.text = flights;
            _flightActions.GoLabel = go;
            _openJobs.text = openJobs;
        }

        public void SetOpenJobs(string title, IReadOnlyList<KeyedLine> lines)
        {
            _openJobsTitle.text = title;
            SetKeyed(_openJobLines, lines);
        }

        public void SetNextFlights(IReadOnlyList<ManifestLine> rows, string none)
        {
            _flightsNone.text = none;
            RowParts.Show(_flightsNone, rows.Count == 0);
            _flights.Begin();
            for (int i = 0; i < rows.Count; i++)
            {
                _flights.Row(rows[i].EntryId).Set(rows[i]);
            }

            _flights.End();
        }

        public void SetNextFlightStatus(int row, string status) => _flights.At(row)?.SetStatus(status);

        // ------------------------------------------------------------------ display settings

        public void SetHighContrast(bool on) => _screen?.EnableInClassList("board-root--high-contrast", on);

        public void SetReduceMotion(bool on) => _screen?.EnableInClassList("board-root--reduce-motion", on);

        public void SetHudScale(float scale)
        {
            _scaled ??= new ScaledBox(_screen, _screen.parent, 0f);
            _scaled.SetScale(scale);
        }
    }
}

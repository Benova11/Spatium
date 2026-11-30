using System;
using System.Collections.Generic;
using Spatium.UI.Elements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Company
{
    /// <summary>The Record's fixed words, set once.</summary>
    public sealed class RecordLabels
    {
        public string Title, Timeline, Flights, Prices, Family, Rival, Back, NewYear, Continue, Menu;
    }

    /// <summary>
    /// The Record (year-one UX §6) as its presenter sees it: the year's header and tally, its timeline, the flights, the summary panel
    /// with the year's end's buttons, the price per kilogram, the rocket's family and the rival's year. Passive; lists are kept by key.
    /// </summary>
    public interface IRecordView
    {
        /// <summary>"Start a new year one".</summary>
        event Action NewYearClicked;

        /// <summary>"Continue into year two".</summary>
        event Action ContinueClicked;

        event Action BackClicked;
        event Action MenuClicked;

        bool TryBind();

        void SetLabels(RecordLabels labels);

        void SetShown(bool shown);

        void SetHeader(string company, string tally);

        /// <summary>The year along a line: a tick a month, the company's flights and firsts above it, the rival's below.</summary>
        void SetTimeline(IReadOnlyList<CalendarMark> marks);

        void SetFlights(IReadOnlyList<TonedKeyedLine> flights, string none);

        /// <summary>
        /// The summary panel: its title, its facts, the answer to the last button pressed (empty for none), and whether the year is over
        /// — the year's end's buttons show then, the way back to the Board otherwise.
        /// </summary>
        void SetSummary(string title, IReadOnlyList<CardRow> facts, string answer, bool yearOver);

        /// <summary>Where this session's playtest log is (or that there is none), under the summary.</summary>
        void SetLog(string line);

        void SetPrices(IReadOnlyList<KeyedLine> lines);

        void SetFamily(IReadOnlyList<KeyedLine> lines);

        void SetRival(IReadOnlyList<TonedKeyedLine> lines);
    }

    /// <summary>The UI Toolkit Record: an overlay of the Board's document, under its top bar.</summary>
    public sealed class RecordView : MonoBehaviour, IRecordView
    {
        /// <summary>Rows of words on each side of the timeline's line (a year's flights and firsts stand closer than a calendar's 60 days).</summary>
        const int TimelineLanes = 4;

        [SerializeField] UIDocument _document;

        VisualElement _root;
        Label _company, _tally, _summaryTitle, _answer, _flightsNone, _log;
        Button _back, _newYear, _continue, _menu;
        CalendarStripElement _timeline;
        KeyedRows<TonedLine> _flights, _rival;
        KeyedRows<FactRowElement> _facts;
        KeyedRows<Label> _prices, _family;

        public event Action NewYearClicked;
        public event Action ContinueClicked;
        public event Action BackClicked;
        public event Action MenuClicked;

        public bool TryBind()
        {
            if (_root != null)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement?.Q("record-root") : null;
            if (root == null)
            {
                return false;
            }

            _company = root.Q<Label>("record-company");
            _tally = root.Q<Label>("record-tally");
            _summaryTitle = root.Q<Label>("record-summary-title");
            _answer = root.Q<Label>("record-answer");
            _log = root.Q<Label>("record-log");
            _flightsNone = root.Q<Label>("record-flights-none");
            _back = root.Q<Button>("record-back");
            _newYear = root.Q<Button>("record-new");
            _continue = root.Q<Button>("record-continue");
            _menu = root.Q<Button>("record-menu");
            _back.clicked += () => BackClicked?.Invoke();
            _newYear.clicked += () => NewYearClicked?.Invoke();
            _continue.clicked += () => ContinueClicked?.Invoke();
            _menu.clicked += () => MenuClicked?.Invoke();
            _timeline = new CalendarStripElement(TimelineLanes, StripSides.YoursAbove);
            root.Q("record-timeline-slot").Add(_timeline);
            _flights = new KeyedRows<TonedLine>(root.Q<ScrollView>("record-flights-list").contentContainer, () => new TonedLine("record-line"));
            _rival = new KeyedRows<TonedLine>(root.Q("record-rival-rows"), () => new TonedLine("record-line"));
            _facts = new KeyedRows<FactRowElement>(root.Q("record-summary-rows"), () => new FactRowElement());
            _prices = new KeyedRows<Label>(root.Q("record-prices-rows"), () => RowParts.Line("board-job-line"));
            _family = new KeyedRows<Label>(root.Q("record-family-rows"), () => RowParts.Line("board-job-line"));
            KeyboardSafety.ButtonsNonFocusable(root);
            _root = root;
            return true;
        }

        public void SetLabels(RecordLabels labels)
        {
            _root.Q<Label>("record-title").text = labels.Title;
            _root.Q<Label>("record-timeline-title").text = labels.Timeline;
            _root.Q<Label>("record-flights-title").text = labels.Flights;
            _root.Q<Label>("record-prices-title").text = labels.Prices;
            _root.Q<Label>("record-family-title").text = labels.Family;
            _root.Q<Label>("record-rival-title").text = labels.Rival;
            _back.text = labels.Back;
            _newYear.text = labels.NewYear;
            _continue.text = labels.Continue;
            _menu.text = labels.Menu;
        }

        public void SetShown(bool shown) => _root.EnableInClassList("record-root--hidden", !shown);

        public void SetHeader(string company, string tally)
        {
            _company.text = company;
            _tally.text = tally;
        }

        public void SetTimeline(IReadOnlyList<CalendarMark> marks) => _timeline.Set(marks);

        public void SetFlights(IReadOnlyList<TonedKeyedLine> flights, string none)
        {
            _flightsNone.text = none;
            RowParts.Show(_flightsNone, flights.Count == 0);
            SetToned(_flights, flights);
        }

        static void SetToned(KeyedRows<TonedLine> rows, IReadOnlyList<TonedKeyedLine> lines)
        {
            rows.Begin();
            for (int i = 0; i < lines.Count; i++)
            {
                rows.Row(lines[i].Key).Set(lines[i].Text, lines[i].Tone);
            }

            rows.End();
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

        public void SetSummary(string title, IReadOnlyList<CardRow> facts, string answer, bool yearOver)
        {
            _summaryTitle.text = title;
            _facts.Begin();
            for (int i = 0; i < facts.Count; i++)
            {
                _facts.Row(facts[i].Name).Set(facts[i]);
            }

            _facts.End();
            _answer.text = answer;
            RowParts.Show(_answer, !string.IsNullOrEmpty(answer));
            RowParts.Show(_newYear, yearOver);
            RowParts.Show(_continue, yearOver);
            RowParts.Show(_menu, yearOver);
            RowParts.Show(_back, !yearOver);
        }

        public void SetLog(string line) => _log.text = line;

        public void SetPrices(IReadOnlyList<KeyedLine> lines) => SetKeyed(_prices, lines);

        public void SetFamily(IReadOnlyList<KeyedLine> lines) => SetKeyed(_family, lines);

        public void SetRival(IReadOnlyList<TonedKeyedLine> lines) => SetToned(_rival, lines);
    }
}

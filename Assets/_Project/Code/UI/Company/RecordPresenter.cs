using System;
using System.Collections.Generic;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.State;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Playtest;
using Spatium.Gameplay.Company.Session;
using Spatium.Services.Playtest;
using Spatium.Services.Input;
using Spatium.UI.Formatting;
using VContainer.Unity;

namespace Spatium.UI.Company
{
    /// <summary>The read models the Record is worded from.</summary>
    public sealed class RecordReaders
    {
        public RecordReaders(IRecordReader record, IRivalReader rival, ICompanyOverviewReader overview, ICompanyCalendar calendar, BoardNames names)
        {
            Record = record;
            Rival = rival;
            Overview = overview;
            Calendar = calendar;
            Names = names;
        }

        public IRecordReader Record { get; }
        public IRivalReader Rival { get; }
        public ICompanyOverviewReader Overview { get; }
        public ICompanyCalendar Calendar { get; }
        public BoardNames Names { get; }
    }

    /// <summary>What the Record can do: back to the Board, on to the desk, out to the title screen, a new company — and what it reports to the playtest log, and where that is.</summary>
    public sealed class RecordActions
    {
        public RecordActions(ICompanyFlow flow, ICompanyExit exit, IRecordFacts facts, IDeskFacts desk, IPlaytestLogLocation log)
        {
            Flow = flow;
            Exit = exit;
            Facts = facts;
            Desk = desk;
            Log = log;
        }

        public ICompanyFlow Flow { get; }
        public ICompanyExit Exit { get; }
        public IRecordFacts Facts { get; }
        public IDeskFacts Desk { get; }
        public IPlaytestLogLocation Log { get; }
    }

    /// <summary>The Record's buttons for scripted runs (captures, tests).</summary>
    public interface IRecordCommands
    {
        void ContinueIntoYearTwo();

        void StartANewYear();
    }

    /// <summary>
    /// Fills the Record (year-one UX §6; S8 T4) from the company's read models while it is up: the year's tally, its timeline, the
    /// flights, the summary with the year's end's buttons, the prices, the family, the rival's year. Read when the Record comes up and
    /// when the company changes under it — never per frame. Year two is not modelled: its button says so, plainly, and the asking is
    /// logged. Holds no rule; the words are <see cref="RecordText"/>'s.
    /// </summary>
    public sealed class RecordPresenter : ITickable, IDisposable, IRecordCommands
    {
        readonly IRecordView _view;
        readonly RecordReaders _readers;
        readonly BoardLive _live;
        readonly RecordActions _actions;
        readonly ICompanyInput _input;
        readonly List<CalendarMark> _marks = new List<CalendarMark>();
        readonly List<TonedKeyedLine> _flights = new List<TonedKeyedLine>(), _rival = new List<TonedKeyedLine>();
        readonly List<CardRow> _facts = new List<CardRow>();
        readonly List<KeyedLine> _prices = new List<KeyedLine>(), _family = new List<KeyedLine>();
        bool _bound, _stale = true;
        int _revision = -1;
        CompanyScreen _screen;
        string _answer = string.Empty;

        public RecordPresenter(IRecordView view, RecordReaders readers, BoardLive live, RecordActions actions, ICompanyInput input)
        {
            _view = view;
            _readers = readers;
            _live = live;
            _actions = actions;
            _input = input;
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

            // A key belongs to the screen that was up when it was pressed (BoardPresenter's rule).
            CompanyScreen screen = _live.Screens.Screen;
            CompanyInputFrame keys = _input.Read();
            if (screen == _screen && screen == CompanyScreen.Record)
            {
                Keys(keys);
                screen = _live.Screens.Screen;
            }

            if (screen != _screen)
            {
                _screen = screen;
                _stale = true;
                _answer = string.Empty;
                _view.SetShown(screen == CompanyScreen.Record);
            }

            if (_screen == CompanyScreen.Record && (_stale || _live.Revision.Revision != _revision))
            {
                _stale = false;
                _revision = _live.Revision.Revision;
                Refresh();
            }
        }

        bool Bind()
        {
            if (!_view.TryBind())
            {
                return false;
            }

            _bound = true;
            _view.SetLabels(new RecordLabels
            {
                Title = RecordText.Title, Timeline = RecordText.Timeline, Flights = RecordText.Flights, Prices = RecordText.Prices, Family = RecordText.Family,
                Rival = RecordText.Rival(_readers.Names.RivalShortName), Back = RecordText.Back, NewYear = RecordText.NewYear, Continue = RecordText.Continue,
                Menu = RecordText.Menu,
            });
            _view.SetShown(false);
            _view.BackClicked += OnBack;
            _view.MenuClicked += OnMenu;
            _view.NewYearClicked += StartANewYear;
            _view.ContinueClicked += ContinueIntoYearTwo;
            return true;
        }

        public void Dispose()
        {
            if (!_bound)
            {
                return;
            }

            _view.BackClicked -= OnBack;
            _view.MenuClicked -= OnMenu;
            _view.NewYearClicked -= StartANewYear;
            _view.ContinueClicked -= ContinueIntoYearTwo;
        }

        void Keys(CompanyInputFrame keys)
        {
            if (keys.Board || keys.Record) OnBack();
            else if (keys.Jobs) _actions.Flow.Go(CompanyScreen.Jobs);
            else if (keys.Design)
            {
                _actions.Desk.OpeningVia(DeskVia.Key);
                _actions.Flow.Go(CompanyScreen.Design);
            }
            else if (keys.Back) OnEscape();
        }

        void OnBack() => _actions.Flow.Go(CompanyScreen.Board);

        void OnMenu() => _actions.Exit.ToMenu();

        /// <summary>Esc: back a layer while the year runs; at its end the Record is the last screen, and Esc is the menu.</summary>
        void OnEscape()
        {
            if (_readers.Overview.Company().Outcome == CompanyOutcome.Running) OnBack();
            else OnMenu();
        }

        public void StartANewYear() => _actions.Exit.ToNewCompany();

        /// <summary>Year two is not modelled (UX §6): the button says so, and the asking is noted (the playtest's "asks for another year").</summary>
        public void ContinueIntoYearTwo()
        {
            _actions.Facts.ContinueAsked();
            _answer = RecordText.YearTwo;
            _stale = true;
        }

        void Refresh()
        {
            CompanyView company = _readers.Overview.Company();
            YearSummary summary = _readers.Record.Summary();
            IReadOnlyList<RecordMarkView> timeline = _readers.Record.Timeline();
            string rival = company.RivalShortName;

            int rivalFlights = 0;
            _marks.Clear();
            _rival.Clear();
            // A tick a month, then the year's marks in day order (the strip gives each a row with room for its words).
            float days = _readers.Calendar.DaysInYear;
            for (int month = 0; month < _readers.Calendar.MonthsInYear; month++)
            {
                string name = _readers.Calendar.ShortMonthName(month);
                _marks.Add(new CalendarMark("month-" + name, _readers.Calendar.MonthStartDay(month) / days, name, CalendarMarkKind.Tick));
            }

            for (int i = 0; i < timeline.Count; i++)
            {
                RecordMarkView mark = timeline[i];
                string destination = _readers.Names.Destination(mark.DestinationId), key = F.Count(i);
                bool theirs = mark.Owner == Party.Rival;
                _marks.Add(new CalendarMark(key, mark.Day / days, RecordText.Mark(F, mark, destination, rival), MarkKind(mark)));
                if (theirs && mark.Kind != RecordMarkKind.First)
                {
                    rivalFlights++;
                    _rival.Add(new TonedKeyedLine(key, mark.Kind == RecordMarkKind.FlightLost ? Tone.Short : Tone.Rival, RecordText.RivalFlight(F, mark, destination)));
                }
            }

            _flights.Clear();
            foreach (FlightRecord flight in _readers.Record.Flights())
            {
                _flights.Add(new TonedKeyedLine(F.Count(flight.Number), flight.Succeeded ? Tone.Fits : Tone.Short,
                    RecordText.Flight(F, flight, _readers.Names.Destination(flight.DestinationId))));
            }

            _facts.Clear();
            _facts.Add(new CardRow(RecordText.Cash, RecordText.FromTo(F.Money(summary.StartCashM), F.Money(summary.CashM))));
            // One read model for the header's tally and the summary's (the year's opening flight is a flight in both).
            _facts.Add(new CardRow(RecordText.FlightsFlown, RecordText.FlightsFact(F, summary.Flights, summary.Lost)));
            _facts.Add(new CardRow(RecordText.JobsWon, RecordText.NamesFact(F, summary.JobsWon)));
            _facts.Add(new CardRow(RecordText.JobsLost, RecordText.NamesFact(F, summary.JobsToRival)));
            _facts.Add(new CardRow(RecordText.Firsts, F.Count(summary.YourFirsts)));
            if (summary.BestCostPerKgLowOrbit.HasValue)
            {
                _facts.Add(new CardRow(RecordText.Price, RecordText.FromTo(F.PerKg(summary.StartCostPerKgLowOrbit), F.PerKg(summary.BestCostPerKgLowOrbit.Value))));
            }

            _facts.Add(new CardRow(RecordText.Satellites, RecordText.SatellitesFact(F, summary)));
            _facts.Add(new CardRow(RecordText.RivalFlights, RecordText.RivalFlightsFact(F, rivalFlights, summary.RivalFailures)));

            ShowPrices(summary, rival);
            ShowFamily();
            _view.SetHeader(RecordText.Company(F, company), RecordText.Tally(F, summary.Flights, summary.Lost, summary.YourFirsts));
            _view.SetTimeline(_marks);
            _view.SetFlights(_flights, RecordText.NoFlights);
            _view.SetSummary(RecordText.SummaryTitle(F, company), _facts, _answer, company.Outcome != CompanyOutcome.Running);
            _view.SetLog(RecordText.Log(_actions.Log.Location));
            _view.SetRival(_rival);
        }

        /// <summary>The one table from a timeline mark to how the strip draws it.</summary>
        static CalendarMarkKind MarkKind(RecordMarkView mark) =>
            mark.Owner == Party.Rival ? CalendarMarkKind.Rival : mark.Kind == RecordMarkKind.FlightLost ? CalendarMarkKind.Lost : CalendarMarkKind.Yours;

        void ShowPrices(YearSummary summary, string rival)
        {
            _prices.Clear();
            _prices.Add(new KeyedLine("you", RecordText.YourPrice(F, summary)));
            IReadOnlyList<PricePoint> theirs = _readers.Rival.PriceHistory();
            if (theirs.Count > 0)
            {
                _prices.Add(new KeyedLine("rival", RecordText.RivalPrice(F, rival, theirs[0], theirs[theirs.Count - 1])));
            }

            _view.SetPrices(_prices);
        }

        void ShowFamily()
        {
            _family.Clear();
            foreach (DesignView design in _readers.Names.Desk.Designs())
            {
                foreach (DesignBlockView block in design.History)
                {
                    _family.Add(new KeyedLine(design.Id + "-" + F.Count(block.Block), RecordText.Block(F, design.Name, block.Block, block.Flights, block.Failures, Built(block.BuiltMonth))));
                }

                _family.Add(new KeyedLine(design.Id + "-" + F.Count(design.Block), RecordText.Block(F, design.Name, design.Block, design.Flights, design.Failures, Built(design.BuiltMonth))));
            }

            _view.SetFamily(_family);
        }

        string Built(int month) => month < 0 ? RecordText.BuiltBeforeTheYear : RecordText.BuiltIn(_readers.Calendar.MonthName(month));
    }
}

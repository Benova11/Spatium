using System;
using System.Collections.Generic;
using Spatium.Company.Commands;
using Spatium.Company.Rules;
using Spatium.Company.State;

namespace Spatium.Company.Session
{
    /// <summary>
    /// One halt of "run to the next event" (UX spec §2.6): the day, and the stopping events of that day the player has not been shown
    /// yet, in the order they happened. <see cref="None"/> when nothing waits.
    /// </summary>
    public sealed class StopHalt
    {
        public static readonly StopHalt None = new StopHalt(-1, Array.Empty<CompanyEvent>(), 0);

        public StopHalt(int dayOfYear, IReadOnlyList<CompanyEvent> events, int lastNumber)
        {
            DayOfYear = dayOfYear;
            Events = events ?? Array.Empty<CompanyEvent>();
            LastNumber = lastNumber;
        }

        public bool Waits => Events.Count > 0;

        /// <summary>Day of the calendar year (0 = 1 January); −1 for <see cref="None"/>.</summary>
        public int DayOfYear { get; }

        /// <summary>Copies of the day's stopping events.</summary>
        public IReadOnlyList<CompanyEvent> Events { get; }

        /// <summary>The number of the last event of the halt: shown through it once the player moves on.</summary>
        public int LastNumber { get; }
    }

    /// <summary>How a press of "run" went: whether anything moved, the months that ended, and why it was refused when it was.</summary>
    public sealed class RunResult
    {
        public RunResult(bool moved, int monthsEnded, IReadOnlyList<string> reasons)
        {
            Moved = moved;
            MonthsEnded = monthsEnded;
            Reasons = reasons ?? Array.Empty<string>();
        }

        public bool Moved { get; }
        public int MonthsEnded { get; }

        /// <summary>Why time did not run (an open question), in the rules' own words; empty otherwise.</summary>
        public IReadOnlyList<string> Reasons { get; }
    }

    /// <summary>What the Board shows of the run: the halt on screen and how far the event stream has been shown.</summary>
    public interface IYearRunReader
    {
        /// <summary>The halt waiting on screen: the earliest unshown stopping events, one day's worth. <see cref="StopHalt.None"/> when none.</summary>
        StopHalt Current { get; }

        /// <summary>Events up to this number have been shown (it rides in a save beside the state).</summary>
        int EventsShown { get; }

        /// <summary>The number of the last event raised so far (0 for none): what a run began after, for the Board's notices.</summary>
        int EventsRaised { get; }
    }

    /// <summary>
    /// "Run to the next event" over the company's month steps (UX spec §2.6): the stopping events are presented one halt a day; a press
    /// moves past the halt on screen to the next one waiting, and only when none waits does time run — months end until one raises a
    /// stopping event, a rule refuses, or the year is over. There is no running past a stop.
    /// </summary>
    public interface IYearRun : IYearRunReader
    {
        /// <summary>A year taken up: events through <paramref name="eventsShown"/> count as shown (0 for a new company).</summary>
        void Begin(int eventsShown);

        RunResult Run();

        /// <summary>
        /// One step of <see cref="Run"/>, for a run that is shown as it goes: past the halt on screen, and — only when no other waits —
        /// one month ended. <see cref="RunResult.MonthsEnded"/> is 1 when time moved. Steps taken until a halt waits, a rule refuses
        /// or the year is over are the same year as one <see cref="Run"/>.
        /// </summary>
        RunResult Step();
    }

    public sealed class YearRun : IYearRun
    {
        /// <summary>A press never ends more months than a year has (a year without a single stop still ends).</summary>
        const int MostMonths = 12;

        readonly ICompanySession _session;
        readonly ICompanyStateSource _source;
        readonly ICompanyStateCopier _copier;

        public YearRun(ICompanySession session, ICompanyStateSource source, ICompanyStateCopier copier)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _copier = copier ?? throw new ArgumentNullException(nameof(copier));
        }

        public int EventsShown { get; private set; }

        public int EventsRaised => _source.Current?.Events.Count ?? 0;

        public StopHalt Current
        {
            get
            {
                CompanyState state = _source.Current;
                if (state == null)
                    return StopHalt.None;
                List<CompanyEvent> events = null;
                int day = -1, last = 0;
                foreach (CompanyEvent e in state.Events)
                {
                    if (e.Number <= EventsShown || !e.StopsByDefault)
                        continue;
                    if (events == null)
                    {
                        events = new List<CompanyEvent>();
                        day = e.DayOfYear;
                    }
                    else if (e.DayOfYear != day)
                    {
                        break;
                    }

                    events.Add(_copier.CopyOf(e));
                    last = e.Number;
                }

                return events == null ? StopHalt.None : new StopHalt(day, events, last);
            }
        }

        public void Begin(int eventsShown) => EventsShown = Math.Max(0, eventsShown);

        public RunResult Run()
        {
            RunResult first = Step();
            if (first.MonthsEnded == 0)
                return first;
            int months = 1;
            while (months < MostMonths && !_source.Current.IsOver() && !Current.Waits)
            {
                RunResult next = Step();
                if (next.MonthsEnded == 0)
                    return new RunResult(true, months, next.Reasons);
                months++;
            }

            return new RunResult(true, months, null);
        }

        public RunResult Step()
        {
            StopHalt halt = Current;
            if (halt.Waits)
            {
                EventsShown = halt.LastNumber;
                if (Current.Waits)
                    return new RunResult(true, 0, null);
            }

            if (_source.Current.IsOver())
                return new RunResult(halt.Waits, 0, null);
            CommandResult ended = _session.Apply(new EndMonth());
            return ended.Accepted ? new RunResult(true, 1, null) : new RunResult(halt.Waits, 0, ended.Reasons);
        }
    }

    /// <summary>
    /// A company year as a save holds it (plain data the save codec walks): the state, and how far its event stream had been shown, so a
    /// loaded year halts where the saved one did.
    /// </summary>
    [Serializable]
    public sealed class CompanySnapshot
    {
        public CompanyState State = new CompanyState();
        public int EventsShown;
    }
}

using System;
using System.Collections.Generic;
using Spatium.Company.Definitions;
using Spatium.Company.Random;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>Every movement of cash goes through here: the balance and the ledger stay in step.</summary>
    public interface ILedger
    {
        /// <summary>Adds <paramref name="amountM"/> (income positive, spending negative) to cash and records it.</summary>
        void Post(CompanyState state, LedgerCategory category, double amountM, string label);
    }

    public sealed class Ledger : ILedger
    {
        public void Post(CompanyState state, LedgerCategory category, double amountM, string label)
        {
            state.CashM += amountM;
            state.Ledger.Add(new LedgerEntry { Month = state.Month, Category = category, AmountM = amountM, Label = label ?? string.Empty });
        }
    }

    /// <summary>The news wire: dated lines from you, the rival and the market.</summary>
    public interface INewsWire
    {
        void Say(CompanyState state, int month, NewsSender sender, string text);
    }

    /// <summary>The paper game's <c>addNews</c>: the day of the month is drawn from the stream <c>"day" + count</c>, 1–27.</summary>
    public sealed class NewsWire : INewsWire
    {
        const int DaysDrawn = 27;

        readonly IKeyedRandom _random;

        public NewsWire(IKeyedRandom random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public void Say(CompanyState state, int month, NewsSender sender, string text)
        {
            // Kept from the paper game on purpose (its addNews draws from rngFor(seed, 'day' + news.length)): the stream is keyed on how
            // many items the wire already holds, so an extra or missing news line moves every later item's day. The port must reproduce the
            // paper year seed for seed (PaperPortTests), so the key stays; give news its own counter only together with the paper game.
            var r = _random.Sequence(_random.SeedOf(state.Seed, "day" + state.News.Count));
            var day = 1 + (int)Math.Floor(r.Next() * DaysDrawn);
            state.News.Add(new NewsItem { Month = month, Day = day, Sender = sender, Text = text });
        }
    }

    /// <summary>
    /// Whether each kind of event stops "run to the next event" by default (UX spec §2.6). One table; settings may turn stops off
    /// per kind later (questions always stop). A year should stop about twelve times (UX spec §8), so the table keeps what needs the
    /// player and sends the rest to the news wire (S8 T2): your own first flight's success and your own first are part of the flight
    /// you gave the go to and watched (the Watch screen's result card and held shot), not a second stop; a flight lost, a first the
    /// rival takes, and everything that asks for a decision still stop. Events on one day are one stop.
    /// </summary>
    public interface ICompanyEventTable
    {
        bool StopsByDefault(CompanyEventType type);

        /// <summary>
        /// Whose notification an event of this kind is on the Board (UX spec §2.4) — things that happened while time ran and did not
        /// stop it: the rival's flights and signings, your own routine launches and deliveries. <see cref="Party.Nobody"/>: none.
        /// </summary>
        Party NoticeFrom(CompanyEventType type);
    }

    public sealed class CompanyEventTable : ICompanyEventTable
    {
        static readonly HashSet<CompanyEventType> Stops = new HashSet<CompanyEventType>
        {
            CompanyEventType.QuestionRaised, CompanyEventType.FirstFlightAwaitingGo, CompanyEventType.RocketReadyWithNothingManifested,
            CompanyEventType.RivalBidSoon, CompanyEventType.DeadlineSoon, CompanyEventType.NewJob, CompanyEventType.DesignReady,
            CompanyEventType.QualificationDone, CompanyEventType.FlightFailed, CompanyEventType.RivalFirstAchieved, CompanyEventType.CashLow,
            CompanyEventType.YearEnded, CompanyEventType.Bankrupt, CompanyEventType.DeadlineMissed,
            // UX §2.6 stop 9 (S8 T6): a first flight's end is a stop whether it reached its orbit or not, and so is a first of yours —
            // the watched flight's result is the halt the Board comes back to. A routine launch that succeeds is not (RoutineLaunch).
            CompanyEventType.FlightSucceeded, CompanyEventType.FirstAchieved,
        };

        static readonly Dictionary<CompanyEventType, Party> Notices = new Dictionary<CompanyEventType, Party>
        {
            { CompanyEventType.RivalFlight, Party.Rival }, { CompanyEventType.RivalSigned, Party.Rival },
            { CompanyEventType.RoutineLaunch, Party.You }, { CompanyEventType.JobDelivered, Party.You },
        };

        public bool StopsByDefault(CompanyEventType type) => Stops.Contains(type);

        public Party NoticeFrom(CompanyEventType type) => Notices.TryGetValue(type, out var from) ? from : Party.Nobody;
    }

    /// <summary>Raises typed, dated events into the state's event list.</summary>
    public interface ICompanyEvents
    {
        /// <summary>An event dated today.</summary>
        void Raise(CompanyState state, CompanyEventType type, string text, string subject);

        /// <summary>An event dated on a given day of the year.</summary>
        void RaiseOn(CompanyState state, int dayOfYear, CompanyEventType type, string text, string subject);
    }

    public sealed class CompanyEvents : ICompanyEvents
    {
        readonly ICompanyCalendar _calendar;
        readonly ICompanyEventTable _table;

        public CompanyEvents(ICompanyCalendar calendar, ICompanyEventTable table)
        {
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
            _table = table ?? throw new ArgumentNullException(nameof(table));
        }

        public void Raise(CompanyState state, CompanyEventType type, string text, string subject) =>
            RaiseOn(state, _calendar.Today(state), type, text, subject);

        public void RaiseOn(CompanyState state, int dayOfYear, CompanyEventType type, string text, string subject)
        {
            _calendar.ToDate(dayOfYear, out var month, out _);
            state.Events.Add(new CompanyEvent
            {
                Number = state.Events.Count + 1, Type = type, Month = month, DayOfYear = dayOfYear, StopsByDefault = _table.StopsByDefault(type),
                Text = text ?? string.Empty, Subject = subject ?? string.Empty,
            });
        }
    }
}

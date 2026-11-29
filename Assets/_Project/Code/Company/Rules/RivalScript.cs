using System;
using Spatium.Company.Definitions;
using Spatium.Company.Random;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>
    /// The scripted rival (paper <c>RIVAL</c>, <c>rivalCan</c>, <c>rivalFlyMonth</c>, <c>rivalFlight</c> and its parts of <c>endMonth</c>): its own
    /// flights on dates, the customers' flights it signed, a prize attempt, its bids on what you leave unsigned. Every flight succeeds
    /// or fails from the game seed on its own stream.
    /// </summary>
    public interface IRivalScript
    {
        bool CanCarry(CompanyState state, string destinationId, double payloadKg, int month);

        /// <summary>The month it would fly a job it takes now.</summary>
        int FlyMonth(CompanyState state, string destinationId, int month);

        /// <summary>Whether it could fly the job this year if it took it in <paramref name="month"/>: its rocket carries the payload there by the month it would fly. Changes nothing.</summary>
        bool CouldTake(CompanyState state, JobState job, int month);

        /// <summary>Hands a job to the rival if it can fly it this year (<see cref="CouldTake"/>); false when it cannot.</summary>
        bool TryTake(CompanyState state, JobState job, int month);

        void FlyOwnFlights(CompanyState state, int month);
        void FlyCustomerFlights(CompanyState state, int month);
        void AttemptPrizes(CompanyState state, int month);
        void PlaceBids(CompanyState state, int month);
    }

    public sealed class RivalScript : IRivalScript
    {
        readonly ScenarioDefinition _scenario;
        readonly IKeyedRandom _random;
        readonly INewsWire _news;
        readonly ICompanyEvents _events;
        readonly IFlightRecords _records;
        readonly ICompanyCalendar _calendar;

        public RivalScript(ScenarioDefinition scenario, IKeyedRandom random, INewsWire news, ICompanyEvents events, IFlightRecords records, ICompanyCalendar calendar)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _news = news ?? throw new ArgumentNullException(nameof(news));
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _records = records ?? throw new ArgumentNullException(nameof(records));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        }

        RivalDefinition Rival => _scenario.Rival;
        string Name => _scenario.Names.RivalShortName;

        public bool CanCarry(CompanyState state, string destinationId, double payloadKg, int month)
        {
            foreach (var reach in Rival.Reach)
            {
                if (reach.DestinationId != destinationId)
                    continue;
                if (reach.NeedsNewUpperStage && month < state.Rival.UpperStageFromMonth)
                    return false;
                return payloadKg <= reach.MaxPayloadKg;
            }
            return false;
        }

        public int FlyMonth(CompanyState state, string destinationId, int month)
        {
            var m = month + 1;
            foreach (var reach in Rival.Reach)
                if (reach.DestinationId == destinationId && reach.NeedsNewUpperStage)
                    m = Math.Max(m, state.Rival.UpperStageFromMonth);
            return m;
        }

        public bool CouldTake(CompanyState state, JobState job, int month)
        {
            var def = _scenario.Job(job.JobId);
            var fm = FlyMonth(state, def.DestinationId, month);
            return fm <= _calendar.LastMonth && CanCarry(state, def.DestinationId, def.PayloadKg, fm);
        }

        public bool TryTake(CompanyState state, JobState job, int month)
        {
            if (!CouldTake(state, job, month))
                return false;
            job.Status = JobStatus.RivalSigned;
            job.RivalFlyMonth = FlyMonth(state, _scenario.Job(job.JobId).DestinationId, month);
            return true;
        }

        bool Fly(CompanyState state, int month, string label, string destinationId, RivalFlightKind kind, string jobId, double failureChance, string key)
        {
            var r = _random.Sequence(_random.SeedOf(state.Seed, "rival" + key));
            var ok = r.Next() >= failureChance;
            state.Rival.Flights.Add(new RivalFlightRecord { Month = month, Label = label, DestinationId = destinationId, Kind = kind, JobId = jobId, Succeeded = ok });
            if (ok)
                state.Rival.Successes++;
            else
                state.Rival.Failures++;
            _events.RaiseOn(state, _calendar.MonthEndDay(month), CompanyEventType.RivalFlight, Name + " flew " + label + (ok ? "." : " and lost it."), destinationId);
            return ok;
        }

        void Say(CompanyState state, int month, NewsSender sender, string text) => _news.Say(state, month, sender, text);

        public void FlyOwnFlights(CompanyState s, int m)
        {
            for (var i = 0; i < Rival.OwnFlights.Count; i++)
            {
                var o = Rival.OwnFlights[i];
                if (o.Month != m)
                    continue;
                var ok = Fly(s, m, o.Label, o.DestinationId, o.TestsNewUpperStage ? RivalFlightKind.UpperStageTest : RivalFlightKind.Own, string.Empty, o.FailureChance,
                    "own" + i);
                if (o.TestsNewUpperStage)
                {
                    if (ok)
                    {
                        s.Rival.UpperStageFromMonth = m + 1;
                        _records.ClaimFirst(s, o.DestinationId, Party.Rival, o.Label);
                    }
                    else
                        s.Rival.UpperStageFromMonth = m + Rival.UpperStageRetryMonths;
                }
                if (ok)
                    _records.ClaimFirst(s, o.DestinationId, Party.Rival, o.Label);
                Say(s, m, NewsSender.Rival, Name + " flew " + o.Label + (ok ? ". Clean flight." : ". It failed. " + Rival.Quotes.OnFailure));
                if (o.TestsNewUpperStage && !ok)
                {
                    foreach (var j in s.Jobs)
                        if (j.Status == JobStatus.RivalSigned && NeedsUpperStage(_scenario.Job(j.JobId).DestinationId))
                            j.RivalFlyMonth = Math.Max(j.RivalFlyMonth, s.Rival.UpperStageFromMonth);
                    Say(s, m, NewsSender.Rival, Name + "'s high-orbit customers wait: next attempt not before " + _calendar.MonthName(Math.Min(_calendar.LastMonth, s.Rival.UpperStageFromMonth)) + ".");
                }
            }
        }

        public void FlyCustomerFlights(CompanyState s, int m)
        {
            foreach (var j in s.Jobs)
            {
                if (j.Status != JobStatus.RivalSigned || j.RivalFlyMonth != m)
                    continue;
                var def = _scenario.Job(j.JobId);
                var ok = Fly(s, m, def.Name, def.DestinationId, RivalFlightKind.Customer, def.Id, Rival.FailureChance, "job" + def.Id + m);
                if (ok)
                {
                    j.Status = JobStatus.RivalDelivered;
                    j.DeliveredBy = Party.Rival;
                    j.DoneMonth = m;
                    _records.ClaimFirst(s, def.DestinationId, Party.Rival, def.Name);
                    Say(s, m, NewsSender.Rival, Name + " delivered " + def.Name + " for " + def.Customer + ".");
                }
                else
                {
                    j.Status = JobStatus.Open;
                    j.RivalBidMonth = -1;
                    j.RivalFlyMonth = -1;
                    j.DeadlineMonth = Math.Min(_calendar.LastMonth, Math.Max(j.DeadlineMonth, m + _scenario.Tunables.Jobs.ReflightExtraMonths));
                    j.Reopened = true;
                    Say(s, m, NewsSender.Rival, Name + " lost " + def.Name + " on the way up. " + Rival.Quotes.OnFailure);
                    Say(s, m, NewsSender.Market, Capital(def.Customer) + " has a spare and is looking for a new ride, by the end of " + _calendar.MonthName(j.DeadlineMonth) + ".");
                }
            }
        }

        public void AttemptPrizes(CompanyState s, int m)
        {
            foreach (var j in s.Jobs)
            {
                var def = _scenario.Job(j.JobId);
                if (!def.IsPrize || j.Status != JobStatus.Open || def.RivalAttemptMonth != m)
                    continue;
                var ok = Fly(s, m, "its attempt at the " + def.Name, def.DestinationId, RivalFlightKind.PrizeAttempt, def.Id, Rival.PrizeAttemptFailureChance, def.Id);
                if (ok)
                {
                    j.Status = JobStatus.RivalDelivered;
                    j.DeliveredBy = Party.Rival;
                    j.DoneMonth = m;
                    s.Firsts.RemoveAll(f => f.DestinationId == def.DestinationId);
                    _records.ClaimFirst(s, def.DestinationId, Party.Rival, def.Name);
                    Say(s, m, NewsSender.Rival, Name + " flew " + def.What + " for the " + def.Name + ". The prize is theirs.");
                }
                else
                    Say(s, m, NewsSender.Rival, Name + "'s attempt at the " + def.Name + " was lost in the upper-stage burn. The prize is still open, to the end of " +
                                                _calendar.MonthName(def.DeadlineMonth) + ".");
            }
        }

        public void PlaceBids(CompanyState s, int m)
        {
            foreach (var j in s.Jobs)
            {
                var def = _scenario.Job(j.JobId);
                if (j.Status != JobStatus.Open || def.IsPrize || j.RivalBidMonth != m)
                    continue;
                if (!TryTake(s, j, m))
                    continue;
                var quotes = Rival.Quotes.OnSigning;
                var text = Name + " signed " + def.Name + ", to fly in " + _calendar.MonthName(j.RivalFlyMonth) + ". " + quotes[s.Rival.Flights.Count % quotes.Count];
                Say(s, m, NewsSender.Rival, text);
                _events.RaiseOn(s, _calendar.MonthEndDay(m), CompanyEventType.RivalSigned, text, def.Id);
            }
        }

        bool NeedsUpperStage(string destinationId)
        {
            foreach (var reach in Rival.Reach)
                if (reach.DestinationId == destinationId)
                    return reach.NeedsNewUpperStage;
            return false;
        }

        static string Capital(string text) => string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}

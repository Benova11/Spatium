using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Company.Definitions;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>Signing jobs.</summary>
    public interface IJobDesk
    {
        /// <summary>Sign an open job (not a prize): it goes on the Manifest on the first flight that can carry it.</summary>
        RuleResult Sign(CompanyState state, string jobId);

        /// <summary>
        /// Pass on an open job: it is noted as declined (off the player's list, no stop for the rival's bid on it) and stays on the
        /// market for the rival. A prize is nobody's to decline — the first to fly wins it.
        /// </summary>
        RuleResult Decline(CompanyState state, string jobId);
    }

    public sealed class JobDesk : IJobDesk
    {
        readonly ScenarioDefinition _scenario;
        readonly IManifest _manifest;

        public JobDesk(ScenarioDefinition scenario, IManifest manifest)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
        }

        public RuleResult Sign(CompanyState state, string jobId)
        {
            if (!state.HasJob(jobId))
                return RuleResult.Refused("Not open.");
            var j = state.Job(jobId);
            if (j.Status != JobStatus.Open || _scenario.Job(jobId).IsPrize)
                return RuleResult.Refused("Not open.");
            j.Status = JobStatus.Signed;
            j.SignedMonth = state.Month;
            j.Declined = false;
            _manifest.PlaceSignedJobs(state);
            return RuleResult.Done;
        }

        public RuleResult Decline(CompanyState state, string jobId)
        {
            if (!state.HasJob(jobId))
                return RuleResult.Refused("Not open.");
            var j = state.Job(jobId);
            if (j.Status != JobStatus.Open)
                return RuleResult.Refused("Not open.");
            if (_scenario.Job(jobId).IsPrize)
                return RuleResult.Refused("A prize is not signed or declined. The first to fly it wins.");
            if (j.Declined)
                return RuleResult.Refused("Already declined.");
            j.Declined = true;
            return RuleResult.Done;
        }
    }

    /// <summary>The market's side of a month: deadlines, new jobs, the rival's price cut.</summary>
    public interface IJobMarket
    {
        /// <summary>Month end: a signed job due this month and not flown costs the penalty and goes to the rival if it can fly it; an open one closes.</summary>
        void SettleDeadlines(CompanyState state, int month);

        /// <summary>A new month: jobs due to appear open (a follow-on goes to whoever flew its predecessor).</summary>
        void OpenNewJobs(CompanyState state);

        /// <summary>
        /// The rival's price cut as its month opens: a question on your best-paid signed job that the rival could fly, or — when you hold
        /// none — the pay of every open job it could fly falls.
        /// </summary>
        void AnnounceUndercut(CompanyState state, int announcedInMonth);
    }

    public sealed class JobMarket : IJobMarket
    {
        readonly ScenarioDefinition _scenario;
        readonly ILedger _ledger;
        readonly IRivalScript _rival;
        readonly INewsWire _news;
        readonly ICompanyEvents _events;
        readonly IQuestionDesk _questions;
        readonly ICompanyCalendar _calendar;

        public JobMarket(ScenarioDefinition scenario, ILedger ledger, IRivalScript rival, INewsWire news, ICompanyEvents events, IQuestionDesk questions,
            ICompanyCalendar calendar)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            _rival = rival ?? throw new ArgumentNullException(nameof(rival));
            _news = news ?? throw new ArgumentNullException(nameof(news));
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _questions = questions ?? throw new ArgumentNullException(nameof(questions));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        }

        public void SettleDeadlines(CompanyState s, int m)
        {
            foreach (var j in s.Jobs)
            {
                if (j.DeadlineMonth != m)
                    continue;
                var def = _scenario.Job(j.JobId);
                if (j.Status == JobStatus.Signed)
                {
                    var pen = CompanyMath.Round2(j.BasePayM * _scenario.Tunables.Jobs.MissPenaltyFraction);
                    _ledger.Post(s, LedgerCategory.Penalty, -pen, def.Name + " missed");
                    j.PenaltyPaidM += pen;
                    string text;
                    if (_rival.TryTake(s, j, m))
                        text = "You missed the " + def.Name + " deadline: " + Money(pen) + " penalty, and the customer moves to " + _scenario.Names.RivalShortName + ".";
                    else
                    {
                        j.Status = JobStatus.Lost;
                        text = "You missed the " + def.Name + " deadline: " + Money(pen) + " penalty. The customer walks away.";
                    }
                    _news.Say(s, m, NewsSender.Market, text);
                    _events.RaiseOn(s, _calendar.MonthTurnDay(m), CompanyEventType.DeadlineMissed, text, def.Id);
                }
                else if (j.Status == JobStatus.Open)
                {
                    j.Status = JobStatus.Expired;
                    _news.Say(s, m, NewsSender.Market, def.Name + " closed without a launch provider.");
                }
            }
        }

        public void OpenNewJobs(CompanyState s)
        {
            foreach (var j in s.Jobs)
            {
                var def = _scenario.Job(j.JobId);
                if (j.Status != JobStatus.Hidden || def.AppearMonth != s.Month)
                    continue;
                if (def.FollowOnOf.Length > 0)
                {
                    var prev = s.Job(def.FollowOnOf);
                    // To whoever flew the first batch — if the rival's rocket can carry this one (S8 T2); otherwise it opens to everyone.
                    if (prev.DeliveredBy == Party.Rival && _rival.TryTake(s, j, s.Month))
                    {
                        _news.Say(s, s.Month, NewsSender.Market, Capital(def.Customer) + " gave " + def.Name + " straight to " + _scenario.Names.RivalShortName +
                                                                 ", who flew the first batch.");
                        continue;
                    }
                    j.Status = JobStatus.Open;
                    if (prev.DeliveredBy == Party.You)
                    {
                        j.RivalBidMonth = Math.Max(j.RivalBidMonth, s.Month + 2);
                        Announce(s, j, def, Capital(def.Customer) + " offers you " + def.Name + " first: " + Tonnes(def.PayloadKg) + " t to " +
                                            _scenario.Destination(def.DestinationId).Name.ToLowerInvariant() + ", " + Money(j.PayM) + ".");
                        continue;
                    }
                }
                j.Status = JobStatus.Open;
                Announce(s, j, def, "New job: " + def.Name + " for " + def.Customer + ". " + Tonnes(def.PayloadKg) + " t to " +
                                    _scenario.Destination(def.DestinationId).Name.ToLowerInvariant() + ", " + Money(j.PayM) +
                                    (def.IsPrize ? ", first to fly wins." : ", by the end of " + _calendar.MonthName(j.DeadlineMonth) + "."));
            }
        }

        public void AnnounceUndercut(CompanyState s, int announcedInMonth)
        {
            var t = _scenario.Tunables.Jobs;
            s.Rival.PriceCutMonth = s.Month;
            var mine = new List<JobState>();
            // A price cut only tempts a customer the rival could actually fly (S8 T2: it bids only for what its rocket can carry).
            foreach (var j in s.Jobs)
                if (j.Status == JobStatus.Signed && !_scenario.Job(j.JobId).IsPrize && _rival.CouldTake(s, j, s.Month))
                    mine.Add(j);
            StableSortByPayDescending(mine);
            _news.Say(s, announcedInMonth, NewsSender.Rival, _scenario.Names.RivalShortName + " cut its prices by " +
                                                             CompanyMath.Round0(t.UndercutFraction * 100).ToString(CultureInfo.InvariantCulture) + " %. " +
                                                             _scenario.Rival.Quotes.OnUndercut);
            if (mine.Count > 0)
                _questions.Raise(s, QuestionKind.RivalUndercut, string.Empty, mine[0].JobId);
            else
                foreach (var j in s.Jobs)
                    if (j.Status == JobStatus.Open && !_scenario.Job(j.JobId).IsPrize && _rival.CouldTake(s, j, s.Month))
                        j.PayM = CompanyMath.Round2(j.PayM * (1 - t.UndercutFraction));
        }

        void Announce(CompanyState s, JobState j, JobDefinition def, string text)
        {
            _news.Say(s, s.Month, NewsSender.Market, text);
            _events.RaiseOn(s, _calendar.MonthStartDay(s.Month), CompanyEventType.NewJob, text, def.Id);
        }

        static void StableSortByPayDescending(List<JobState> jobs)
        {
            for (var i = 1; i < jobs.Count; i++)
            {
                var x = jobs[i];
                var k = i - 1;
                while (k >= 0 && jobs[k].PayM < x.PayM)
                {
                    jobs[k + 1] = jobs[k];
                    k--;
                }
                jobs[k + 1] = x;
            }
        }

        static string Tonnes(double kg) => (kg / 1000.0).ToString("0.##", CultureInfo.InvariantCulture);
        static string Money(double m) => m.ToString("0.0", CultureInfo.InvariantCulture) + " M";
        static string Capital(string text) => string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}

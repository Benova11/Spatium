using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Spatium.Company.Commands;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Tests.EditMode.Company.Strategies;

namespace Spatium.Tests.EditMode.Company
{
    /// <summary>
    /// What the Board and the Record stand on (S8 T4): declining a job is a command — the log replays it, Undo takes it back, the market
    /// does not know of it; a run taken a month at a time is the same year as one taken in one go; a notice is something that happened
    /// without stopping the run; and the Record's summary is the year's own books.
    /// </summary>
    public sealed class BoardAndRecordModelTests
    {
        /// <summary>An open job the rocket as built can fly and the rival will bid on.</summary>
        static JobView ContestedJob(CompanyRig rig) =>
            rig.Jobs.Jobs().First(j => j.Status == JobStatus.Open && j.RivalBidDay >= 0 && j.Fit.State == FitState.Fits);

        /// <summary>
        /// Ends months until a job is open that the rocket can fly and the rival bids on in a later month — the one a decline changes
        /// anything for (the warning of a bid is raised as the bid's month opens) — and returns it.
        /// </summary>
        static string RunToAJobTheRivalBidsOnLater(CompanyRig rig)
        {
            for (int guard = 0; guard < 12; guard++)
            {
                int monthEnd = rig.Calendar.MonthEndDay(rig.State.Month);
                JobView job = rig.Jobs.Jobs().FirstOrDefault(j => j.Status == JobStatus.Open && !j.IsPrize && j.RivalBidDay > monthEnd && j.Fit.State == FitState.Fits);
                if (job != null)
                {
                    return job.Id;
                }

                Assert.That(rig.Do(new EndMonth()).Accepted);
            }

            Assert.Fail("the year offers no job the rival bids on in a later month");
            return null;
        }

        static void EndTheYear(CompanyRig rig)
        {
            for (int guard = 0; !rig.State.IsOver(); guard++)
            {
                Assert.That(guard, Is.LessThan(40), "the year ends");
                if (!rig.Do(new EndMonth()).Accepted)
                {
                    QuestionView question = rig.Events.Questions().First();
                    Assert.That(rig.Do(new AnswerQuestion(question.Id, question.Options[0])).Accepted);
                }
            }
        }

        [Test]
        public void A_declined_job_replays_from_the_log_and_stays_on_the_market_for_the_rival()
        {
            CompanyRig untouched = CompanyRig.Real();
            untouched.Start("decline");
            string job = RunToAJobTheRivalBidsOnLater(untouched);
            EndTheYear(untouched);

            CompanyRig rig = CompanyRig.Real();
            rig.Start("decline");
            Assert.That(RunToAJobTheRivalBidsOnLater(rig), Is.EqualTo(job));
            Assert.That(rig.Do(new DeclineJob(job)).Accepted);
            Assert.That(rig.Jobs.Jobs().First(j => j.Id == job).Declined, Is.True);
            Assert.That(rig.State.Jobs.First(j => j.JobId == job).Status, Is.EqualTo(JobStatus.Open), "the market does not know");
            Assert.That(rig.State.Decisions[rig.State.Decisions.Count - 1].Kind, Is.EqualTo("decline"), "a decision of the player's, in the decision log");
            Assert.That(rig.Do(new DeclineJob(job)).Accepted, Is.False, "once");
            EndTheYear(rig);

            // The same seed and the same commands are the same year.
            CompanyRig replay = CompanyRig.Real();
            replay.ProvesAtOnce = false;
            replay.Start("decline");
            foreach (ICompanyCommand command in rig.Session.History)
            {
                Assert.That(replay.Session.Apply(command).Accepted, command.Describe());
            }

            Assert.That(replay.Walker.Hash(replay.State), Is.EqualTo(rig.Walker.Hash(rig.State)));
            Assert.That(replay.State.Jobs.First(j => j.JobId == job).Declined, Is.True);

            // The rival takes it exactly as it would have: a decline is the player's note, not the market's.
            JobState left = untouched.State.Jobs.First(j => j.JobId == job), declined = rig.State.Jobs.First(j => j.JobId == job);
            Assert.That(left.Status, Is.EqualTo(JobStatus.RivalDelivered).Or.EqualTo(JobStatus.RivalSigned), "the rival bids on a job nobody signed");
            Assert.That(declined.Status, Is.EqualTo(left.Status));
            Assert.That(declined.RivalFlyMonth, Is.EqualTo(left.RivalFlyMonth));
            // And the run no longer stops to warn of the bid on it.
            Assert.That(untouched.State.Events.Count(e => e.Type == CompanyEventType.RivalBidSoon && e.Subject == job), Is.EqualTo(1));
            Assert.That(rig.State.Events.Count(e => e.Type == CompanyEventType.RivalBidSoon && e.Subject == job), Is.EqualTo(0));
        }

        [Test]
        public void Undo_takes_a_decline_back_and_a_prize_or_a_signed_job_cannot_be_declined()
        {
            CompanyRig rig = CompanyRig.Real();
            rig.Start("decline-undo");
            ulong before = rig.Walker.Hash(rig.State);
            string job = ContestedJob(rig).Id;
            Assert.That(rig.Do(new DeclineJob(job)).Accepted);
            Assert.That(rig.Session.Undo(), Is.True);
            Assert.That(rig.Walker.Hash(rig.State), Is.EqualTo(before));

            Assert.That(rig.Do(new SignJob(job)).Accepted);
            Assert.That(rig.Do(new DeclineJob(job)).Accepted, Is.False, "a signed job is broken, not declined");
            string prize = rig.Scenario.Jobs.First(j => j.IsPrize).Id;
            while (rig.State.Jobs.First(j => j.JobId == prize).Status == JobStatus.Hidden && !rig.State.IsOver())
            {
                if (!rig.Do(new EndMonth()).Accepted)
                {
                    QuestionView question = rig.Events.Questions().First();
                    rig.Do(new AnswerQuestion(question.Id, question.Options[0]));
                }
            }

            Assert.That(rig.State.Jobs.First(j => j.JobId == prize).Status, Is.EqualTo(JobStatus.Open), "the prize opens in the year");
            Assert.That(rig.Do(new DeclineJob(prize)).Accepted, Is.False);
        }

        [Test]
        public void A_run_taken_a_month_at_a_time_is_the_same_year_as_one_taken_in_one_go()
        {
            CompanyRig whole = CompanyRig.Real(), stepped = CompanyRig.Real();
            var run = new YearRun(whole.Session, whole.Source, whole.Walker);
            var steps = new YearRun(stepped.Session, stepped.Source, stepped.Walker);
            whole.Start("steps");
            stepped.Start("steps");
            run.Begin(0);
            steps.Begin(0);
            string job = ContestedJob(whole).Id;
            whole.Do(new SignJob(job));
            stepped.Do(new SignJob(job));

            for (int press = 0; !whole.State.IsOver() || run.Current.Waits; press++)
            {
                Assert.That(press, Is.LessThan(400), "the year ends");
                RunResult went = run.Run();
                int months = 0;
                RunResult step;
                do
                {
                    int month = stepped.State.Month;
                    step = steps.Step();
                    Assert.That(stepped.State.Month - month, Is.EqualTo(step.MonthsEnded).And.LessThanOrEqualTo(1), "a step ends one month at most");
                    months += step.MonthsEnded;
                }
                while (step.MonthsEnded == 1 && !steps.Current.Waits && !stepped.State.IsOver());

                Assert.That(months, Is.EqualTo(went.MonthsEnded));
                Assert.That(step.Reasons, Is.EqualTo(went.Reasons));
                Assert.That(steps.EventsShown, Is.EqualTo(run.EventsShown));
                Assert.That(stepped.Walker.Hash(stepped.State), Is.EqualTo(whole.Walker.Hash(whole.State)));
                if (went.Reasons.Count > 0)
                {
                    QuestionView question = whole.Events.Questions().First();
                    whole.Do(new AnswerQuestion(question.Id, question.Options[0]));
                    stepped.Do(new AnswerQuestion(question.Id, question.Options[0]));
                }
            }

            Assert.That(stepped.State.IsOver(), Is.True);
        }

        [Test]
        public void A_notice_is_something_that_happened_without_stopping_the_run_newest_first()
        {
            CompanyRig rig = CompanyRig.Real();
            new StrategyBot(RealYearStrategies.EngineeringLed()).Play(rig, "year-one");
            List<CompanyEvent> events = rig.State.Events;

            IReadOnlyList<NoticeView> all = rig.Events.Notices(0, int.MaxValue);
            Assert.That(all.Select(n => n.Number), Is.Ordered.Descending);
            Assert.That(all.Any(n => n.From == Party.Rival), "the rival flew this year");
            Assert.That(all.Any(n => n.From == Party.You), "and so did you, on a route");
            foreach (NoticeView notice in all)
            {
                CompanyEvent source = events[notice.Number - 1];
                Assert.That(source.StopsByDefault, Is.False, "a stop is shown as a stop, not twice");
                Assert.That(notice.From, Is.EqualTo(source.Type == CompanyEventType.RivalFlight || source.Type == CompanyEventType.RivalSigned ? Party.Rival : Party.You));
                Assert.That(notice.Text, Is.EqualTo(source.Text));
            }

            // A rival flight is always noticed; a new job (a stop) and the month's income never are.
            Assert.That(all.Count(n => n.Type == CompanyEventType.RivalFlight), Is.EqualTo(events.Count(e => e.Type == CompanyEventType.RivalFlight)));
            Assert.That(all.Any(n => n.Type == CompanyEventType.NewJob || n.Type == CompanyEventType.Income), Is.False);

            int after = all[all.Count / 2].Number;
            IReadOnlyList<NoticeView> newest = rig.Events.Notices(after, 2);
            Assert.That(newest.Count, Is.EqualTo(2));
            Assert.That(newest[0].Number, Is.EqualTo(all[0].Number));
            Assert.That(newest[1].Number, Is.EqualTo(all[1].Number));
            Assert.That(rig.Events.Notices(all[0].Number, 2), Is.Empty, "nothing since the newest");
        }

        /// <summary>The Record's summary against the year's own books: cash is the start plus every ledger line, a flight is won or lost, a job is one company's.</summary>
        [Test]
        public void The_records_summary_is_the_years_own_books()
        {
            CompanyRig rig = CompanyRig.Real();
            CompanyState s = new StrategyBot(RealYearStrategies.EngineeringLed()).Play(rig, "year-one");
            YearSummary summary = rig.Record.Summary();

            double start = rig.Scenario.Tunables.Economy.StartCashM;
            Assert.That(summary.StartCashM, Is.EqualTo(start));
            Assert.That(summary.CashM, Is.EqualTo(start + s.Ledger.Sum(e => e.AmountM)).Within(1e-6), "cash is the start plus the ledger");
            Assert.That(summary.LedgerTotals.Sum(t => t.Value), Is.EqualTo(summary.CashM - start).Within(1e-6));

            // The opening flight is a flight: the summary counts what the Record lists.
            List<FlightRecord> own = s.Flights.ToList();
            Assert.That(own.Count(f => f.Origin == FlightOrigin.Opening), Is.EqualTo(1));
            Assert.That(summary.OwnSatellitesInOrbit, Is.EqualTo(s.Assets.Count + s.Constellation.Up), "Relay-1 is a satellite in orbit");
            Assert.That(summary.OwnSatellitesInOrbit, Is.GreaterThanOrEqualTo(1));
            Assert.That(own, Is.Not.Empty);
            Assert.That(summary.Flights, Is.EqualTo(own.Count));
            Assert.That(summary.Succeeded + summary.Lost, Is.EqualTo(summary.Flights));
            Assert.That(summary.Lost, Is.EqualTo(own.Count(f => !f.Succeeded)));

            Assert.That(summary.JobsWon, Is.EquivalentTo(s.Jobs.Where(j => j.Status == JobStatus.Delivered).Select(j => rig.Scenario.Job(j.JobId).Name)));
            Assert.That(summary.JobsToRival, Is.EquivalentTo(s.Jobs.Where(j => j.Status == JobStatus.RivalDelivered).Select(j => rig.Scenario.Job(j.JobId).Name)));
            Assert.That(summary.JobsWon.Intersect(summary.JobsToRival), Is.Empty);
            Assert.That(summary.RivalSuccesses + summary.RivalFailures, Is.EqualTo(s.Rival.Flights.Count));
            Assert.That(summary.Outcome, Is.EqualTo(CompanyOutcome.YearEnded));
            // The price per kilogram to low orbit only comes down from the year's first figure (the learning curve and better blocks).
            Assert.That(summary.BestCostPerKgLowOrbit.Value, Is.LessThanOrEqualTo(summary.StartCostPerKgLowOrbit));
            Assert.That(rig.Record.CostPerKgHistory()[0].CostPerKg, Is.EqualTo(summary.StartCostPerKgLowOrbit));
        }

        /// <summary>The Record's timeline holds every flight of either company once, on its day, and each first on the day of a flight that could have made it.</summary>
        [Test]
        public void The_records_timeline_is_every_flight_and_first_of_the_year_in_day_order()
        {
            CompanyRig rig = CompanyRig.Real();
            CompanyState s = new StrategyBot(RealYearStrategies.EngineeringLed()).Play(rig, "year-one");
            IReadOnlyList<RecordMarkView> marks = rig.Record.Timeline();

            Assert.That(marks.Select(m => m.Day), Is.Ordered.Ascending);
            List<RecordMarkView> yours = marks.Where(m => m.Owner == Party.You && m.Kind != RecordMarkKind.First).ToList();
            Assert.That(yours.Select(m => m.FlightNumber), Is.EquivalentTo(s.Flights.Select(f => f.Number)), "each flight once");
            foreach (RecordMarkView mark in yours)
            {
                FlightRecord flight = s.Flights.Single(f => f.Number == mark.FlightNumber);
                Assert.That(mark.Day, Is.EqualTo(flight.DayOfYear));
                Assert.That(mark.Kind == RecordMarkKind.FlightLost, Is.EqualTo(!flight.Succeeded));
                Assert.That(mark.Cause.Length > 0, Is.EqualTo(!flight.Succeeded), "a lost flight says why, a flown one says nothing");
            }

            List<RecordMarkView> theirs = marks.Where(m => m.Owner == Party.Rival && m.Kind != RecordMarkKind.First).ToList();
            Assert.That(theirs.Count, Is.EqualTo(s.Rival.Flights.Count));
            Assert.That(theirs.Count(m => m.Kind == RecordMarkKind.FlightLost), Is.EqualTo(s.Rival.Failures));

            List<RecordMarkView> firsts = marks.Where(m => m.Kind == RecordMarkKind.First).ToList();
            Assert.That(firsts.Select(m => m.DestinationId), Is.EquivalentTo(s.Firsts.Select(f => f.DestinationId)), "one first a destination");
            Assert.That(firsts, Is.Not.Empty);
            foreach (RecordMarkView first in firsts)
            {
                // A first is a flight that reached the destination: it stands on the day of one, by the same company.
                Assert.That(marks.Any(m => m.Kind == RecordMarkKind.Flight && m.Owner == first.Owner && m.DestinationId == first.DestinationId && m.Day == first.Day),
                    $"the first to {first.DestinationId} on day {first.Day} has its flight");
                Assert.That(marks.Any(m => m.Kind == RecordMarkKind.Flight && m.DestinationId == first.DestinationId && m.Day < first.Day), Is.False,
                    "and nobody reached it before");
            }
        }
    }
}

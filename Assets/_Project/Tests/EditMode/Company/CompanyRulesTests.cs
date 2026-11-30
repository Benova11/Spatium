using System;
using System.Linq;
using NUnit.Framework;
using Spatium.Company.Commands;
using Spatium.Company.Flight;
using Spatium.Company.Rules;
using Spatium.Company.Scenarios;
using Spatium.Company.State;

namespace Spatium.Tests.EditMode.Company
{
    /// <summary>The company rules that decide the year: grounding, deadlines, the rival's bids, refusals, the opening flight, the Manifest.</summary>
    public sealed class CompanyRulesTests
    {
        /// <summary>Every flight fails the same way (or succeeds), whatever its seed: the rules' reaction is what is under test.</summary>
        sealed class ScriptedResolver : IFlightResolver
        {
            readonly FlightFailure _failure;

            public ScriptedResolver(FlightFailure failure) => _failure = failure;

            public FlightResolution Resolve(FlightRequest request) =>
                new FlightResolution(_failure, new FlightEstimate(100, 0.02, 1.36, 1.2, 0.8), 100, 0.02, 0.02, 0.02);
        }

        static readonly FlightFailure TorchFails = new FlightFailure(FlightFailureKind.Routine, FlightBeat.MaxQ, "Torch engine (stage 1)", "a turbopump bearing wore through", "torch", "routine:1");
        static readonly FlightFailure ValveFails = new FlightFailure(FlightFailureKind.Routine, FlightBeat.UpperBurn, "upper-stage pressurisation valve", "a valve stuck open", "", "structure");

        static DesignSheet Sheet(string e1, int n1, int s1, string e2, int n2, int s2, string fairing) =>
            new DesignSheet(new StageDesign(e1, n1, s1), new StageDesign(e2, n2, s2), fairing);

        static string Entry(CompanyRig rig, string jobId) => rig.State.Manifest.First(e => e.JobIds.Contains(jobId)).Id;

        static FlightPlan Plan(CompanyRig rig, string designId, string dest, params string[] jobs) =>
            rig.Planner.Plan(rig.State, new FlightOrder(designId, dest, jobs, SpareRoomUse.LeaveEmpty));

        [Test]
        public void An_engine_failure_grounds_every_design_using_that_engine_and_only_those()
        {
            var rig = new CompanyRig(new PaperYearOneScenario(), new ScriptedResolver(TorchFails));
            rig.Start("1");
            rig.State.EngineLine("hal").Qualified = true;
            rig.State.EngineLine("vela").Qualified = true;
            Assert.That(rig.Do(new AddDesignVariant(Sheet("torch", 5, 8, "torch", 1, 6, "std"), "Wren S")).Accepted);
            Assert.That(rig.Do(new AddDesignVariant(Sheet("hal", 5, 12, "vela", 1, 7, "std"), "Wren H")).Accepted);
            Assert.That(rig.Do(new SignJob("lattice1")).Accepted);
            Assert.That(rig.Do(new GoForLaunch(Entry(rig, "lattice1"))).Accepted);

            var q = rig.State.Questions.Single();
            Assert.That(q.Kind, Is.EqualTo(QuestionKind.ExpediteInvestigation));
            Assert.That(rig.Do(new EndMonth()).Accepted, Is.False, "the question stops the month");
            Assert.That(rig.Do(new AnswerQuestion(q.Id, QuestionAnswer.NormalPace)).Accepted);
            Assert.That(rig.Do(new EndMonth()).Accepted);
            rig.State.Factory.RocketsReady = 3;

            Assert.That(Plan(rig, "d1", "leo").Reasons, Has.Some.StartsWith("Torch is grounded"));
            Assert.That(Plan(rig, "d2", "leo").Reasons, Has.Some.StartsWith("Torch is grounded"));
            Assert.That(Plan(rig, "d3", "leo").Reasons, Has.None.Contains("grounded"));
            Assert.That(rig.State.Job("lattice1").Status, Is.EqualTo(JobStatus.Signed), "the customer re-flies once");
            Assert.That(rig.State.Job("lattice1").PayM, Is.EqualTo(7.5), "at 75 % of the price");
        }

        [Test]
        public void Expediting_the_investigation_brings_the_engine_back_next_month()
        {
            var rig = new CompanyRig(new PaperYearOneScenario(), new ScriptedResolver(TorchFails));
            rig.Start("1");
            rig.Do(new SignJob("lattice1"));
            rig.Do(new GoForLaunch(Entry(rig, "lattice1")));
            var cash = rig.State.CashM;
            Assert.That(rig.Do(new AnswerQuestion(rig.State.Questions[0].Id, QuestionAnswer.Expedite)).Accepted);
            Assert.That(rig.State.CashM, Is.EqualTo(cash - 2.0).Within(1e-12));
            rig.Do(new EndMonth());
            Assert.That(Plan(rig, "d1", "leo", "lattice1").Reasons, Has.None.Contains("grounded"));
        }

        [Test]
        public void A_missed_deadline_costs_the_penalty_and_the_job_goes_to_the_rival()
        {
            var rig = CompanyRig.Paper();
            rig.Start("1");
            Assert.That(rig.Do(new SignJob("meridian")).Accepted);
            var before = rig.State.CashM;
            for (var m = 0; m < 4; m++)
            {
                Assert.That(rig.State.Job("meridian").Status, Is.EqualTo(JobStatus.Signed), "a first flight waits for the go");
                Assert.That(rig.Do(new EndMonth()).Accepted);
            }
            var j = rig.State.Job("meridian");
            Assert.That(j.Status, Is.EqualTo(JobStatus.RivalSigned));
            Assert.That(j.RivalFlyMonth, Is.EqualTo(4));
            Assert.That(j.PenaltyPaidM, Is.EqualTo(3.6));
            Assert.That(rig.State.Ledger.Where(e => e.Category == LedgerCategory.Penalty).Sum(e => e.AmountM), Is.EqualTo(-3.6));
            Assert.That(rig.State.CashM, Is.LessThan(before - 3.6));
        }

        [Test]
        public void A_signed_job_the_rival_would_have_taken_is_not_taken()
        {
            var unsigned = CompanyRig.Paper();
            unsigned.Start("1");
            unsigned.Do(new EndMonth());
            Assert.That(unsigned.State.Job("lattice1").Status, Is.EqualTo(JobStatus.RivalSigned), "the rival bids on Lattice at the end of January");

            var signed = CompanyRig.Paper();
            signed.Start("1");
            signed.Do(new SignJob("lattice1"));
            Assert.That(signed.Do(new SetManifestHold(Entry(signed, "lattice1"), ManifestHold.Held)).Accepted);
            signed.Do(new EndMonth());
            Assert.That(signed.State.Job("lattice1").Status, Is.EqualTo(JobStatus.Signed));
            Assert.That(signed.State.Flights, Is.Empty, "a held route flight does not launch on its own");
        }

        [Test]
        public void Route_flights_launch_on_their_own_and_first_flights_wait_for_the_go()
        {
            var rig = CompanyRig.Paper();
            rig.Start("2");
            rig.Do(new SignJob("lattice1"));
            rig.Do(new SignJob("meridian"));
            Assert.That(rig.ManifestRows.Rows().Select(r => r.FirstFlight), Is.EqualTo(new[] { false, true }));
            rig.Do(new EndMonth());
            Assert.That(rig.State.Flights.Count, Is.EqualTo(1));
            Assert.That(rig.State.Flights[0].JobIds, Is.EqualTo(new[] { "lattice1" }));
            Assert.That(rig.State.Job("meridian").Status, Is.EqualTo(JobStatus.Signed));
            Assert.That(rig.State.Events.Any(e => e.Type == CompanyEventType.FirstFlightAwaitingGo), Is.False, "no rocket is ready in February");
        }

        /// <summary>
        /// Gate-4 C-B1, by hand. January, no rocket ready and none begun; the factory builds half a rocket a month, so the first flight
        /// on the Manifest gets its rocket at the end of February and flies in March (1 Mar = day 31 + 28 = 59). Lattice is signed in
        /// January and made due at the end of February (day 58): its only slot is a month late.
        /// </summary>
        [Test]
        public void A_signed_job_on_a_flight_planned_after_its_deadline_is_flagged_and_stops_the_run()
        {
            var rig = new CompanyRig(new PaperYearOneScenario(), new ScriptedResolver(FlightFailure.None));
            rig.Start("1");
            Assert.That(rig.Scenario.Tunables.Factory.RocketsPerMonth, Is.EqualTo(0.5), "the case's premise");
            rig.State.Factory.RocketsReady = 0;
            rig.State.Factory.Progress = 0;
            Assert.That(rig.Do(new SignJob("lattice1")).Accepted);
            rig.State.Job("lattice1").DeadlineMonth = 1;

            var row = rig.ManifestRows.Rows().Single();
            Assert.That(row.EstimatedDay, Is.EqualTo(59), "flies 1 Mar");
            Assert.That((row.Late, row.LateJobId, row.LateDeadlineDay), Is.EqualTo((true, "lattice1", 58)), "due 28 Feb");
            var card = rig.Jobs.Jobs().Single(j => j.Id == "lattice1");
            Assert.That((card.FliesLate, card.FlightDay, card.DeadlineDay), Is.EqualTo((true, 59, 58)), "the card says it at the moment of signing");

            Assert.That(rig.Do(new EndMonth()).Accepted);
            // February opens (1 Feb = day 31): half a rocket built, the flight is still March's. One warning, as the month opens.
            var warning = rig.State.Events.Single(e => e.Type == CompanyEventType.DeadlineSoon);
            Assert.That((warning.Subject, warning.DayOfYear, warning.StopsByDefault), Is.EqualTo(("lattice1", 31, true)));
            Assert.That(warning.Text, Is.EqualTo("Lattice swarm is due by the end of February, but its flight is planned in March. Move it up the Manifest or build faster, or it is missed."));

            Assert.That(rig.Do(new EndMonth()).Accepted);
            Assert.That(rig.State.Job("lattice1").PenaltyPaidM, Is.GreaterThan(0), "and it was true: the deadline is missed");
        }

        /// <summary>The same case with half a rocket already built: it is ready at the end of January, flies in February, in time — no flag, no warning.</summary>
        [Test]
        public void A_signed_job_on_a_flight_planned_in_its_deadline_month_is_not_flagged()
        {
            var rig = new CompanyRig(new PaperYearOneScenario(), new ScriptedResolver(FlightFailure.None));
            rig.Start("1");
            rig.State.Factory.RocketsReady = 0;
            rig.State.Factory.Progress = 0.5;
            Assert.That(rig.Do(new SignJob("lattice1")).Accepted);
            rig.State.Job("lattice1").DeadlineMonth = 1;

            var row = rig.ManifestRows.Rows().Single();
            Assert.That((row.EstimatedDay, row.Late), Is.EqualTo((31, false)), "flies 1 Feb");
            Assert.That(rig.Do(new EndMonth()).Accepted);
            Assert.That(rig.State.Events.Any(e => e.Type == CompanyEventType.DeadlineSoon), Is.False);
            Assert.That(rig.Do(new EndMonth()).Accepted);
            Assert.That(rig.State.Job("lattice1").DeliveredBy, Is.EqualTo(Party.You));
        }

        [Test]
        public void Each_invalid_plan_says_why_in_plain_words()
        {
            var rig = new CompanyRig(new PaperYearOneScenario(), new ScriptedResolver(FlightFailure.None));
            rig.Start("1");
            rig.Do(new SignJob("lattice1"));
            rig.Do(new SignJob("halo"));
            Assert.That(Plan(rig, "d1", "polar").Reasons, Has.Member("Nothing to carry: pick a job, your own satellites or market cargo."));
            Assert.That(Plan(rig, "d1", "high", "halo").Reasons, Has.Member("A payload needs the wide nose cover."));
            Assert.That(Plan(rig, "d1", "high", "halo").Reasons, Has.Some.StartsWith("Not enough push: "));
            Assert.That(rig.Planner.Plan(rig.State, new FlightOrder("d1", "moon", new string[0], SpareRoomUse.MarketCargo)).Reasons, Has.Member("No customer for that yet."));

            Assert.That(rig.Do(new GoForLaunch(Entry(rig, "lattice1"))).Accepted);
            Assert.That(Plan(rig, "d1", "leo", "lattice1").Reasons, Has.Member("No rocket is ready in the factory."));

            rig.State.Factory.RocketsReady = 3;
            rig.Do(new PlanFlight("d1", "leo", new string[0], SpareRoomUse.MarketCargo));
            Assert.That(rig.Do(new GoForLaunch(rig.State.Manifest.Last().Id)).Accepted, "market cargo on the proven route");
            Assert.That(rig.Planner.Plan(rig.State, new FlightOrder("d1", "leo", new string[0], SpareRoomUse.MarketCargo)).Reasons,
                Has.Member("The pad is booked up this month."));

            rig.Do(new EndMonth());
            rig.State.Factory.RocketsReady = 3;
            rig.Do(new PlanFlight("d1", "leo", new string[0], SpareRoomUse.MarketCargo));
            rig.Do(new GoForLaunch(rig.State.Manifest.Last().Id));
            Assert.That(rig.Do(new CommitDesignBlock("d1", Sheet("torch", 5, 8, "torch", 1, 6, "std"))).Accepted);
            Assert.That(Plan(rig, "d1", "polar").Reasons,
                Has.Member("The first flight of a new block needs the pad for the whole month, and the pad has already flown this month."));

            Assert.That(rig.Do(new AddDesignVariant(Sheet("torch", 1, 12, "torch", 1, 6, "std"), "Wren T")).Accepted);
            var variant = rig.State.Designs.Last().Id;
            Assert.That(Plan(rig, variant, "leo").Reasons, Has.Some.Contains("is still being refitted (ready in March)"));
            Assert.That(Plan(rig, variant, "leo").Reasons, Has.Some.StartsWith("Lift-off thrust-to-weight 0.").And.Some.EndsWith("the rocket would barely leave the pad."));
        }

        [Test]
        public void A_failure_with_no_engine_to_blame_stands_the_design_down_for_the_month()
        {
            var rig = new CompanyRig(new PaperYearOneScenario(), new ScriptedResolver(ValveFails));
            rig.Start("1");
            rig.State.Factory.RocketsReady = 2;
            rig.Do(new SignJob("lattice1"));
            rig.Do(new GoForLaunch(Entry(rig, "lattice1")));
            Assert.That(rig.State.Questions, Is.Empty, "nothing is grounded");
            Assert.That(Plan(rig, "d1", "leo", "lattice1").Reasons, Has.Member("Wren is standing down while the last failure is investigated."));
            rig.Do(new EndMonth());
            Assert.That(Plan(rig, "d1", "leo", "lattice1").Reasons, Has.None.Contains("standing down"));
        }

        [Test]
        public void The_opening_flight_always_puts_Relay_1_up_and_it_earns_its_trial_income()
        {
            foreach (var seed in new[] { "1", "2", "3", "seed with words", "99999" })
            {
                var rig = CompanyRig.YearOne();
                rig.Start(seed);
                var opening = rig.State.Flights.Single();
                Assert.That(opening.Origin, Is.EqualTo(FlightOrigin.Opening));
                Assert.That(opening.Succeeded, seed);
                Assert.That(rig.State.Assets.Single().Name, Is.EqualTo("Relay-1"));
                Assert.That(rig.State.CashM, Is.EqualTo(20.0), "paid for before the year");
                rig.Do(new SignJob("lattice1"));
                rig.Do(new SetManifestHold(Entry(rig, "lattice1"), ManifestHold.Held));
                rig.Do(new EndMonth());
                Assert.That(rig.State.Ledger.Single(e => e.Category == LedgerCategory.TrialIncome).AmountM, Is.EqualTo(0.6));
            }
            Assert.That(CompanyRig.YearOne().Scenario.Jobs.Any(j => j.IsPrize), Is.False, "no Moon prize in year one");
        }

        [Test]
        public void Coverage_saturates_and_a_band_below_service_earns_nothing()
        {
            var rig = CompanyRig.YearOne();
            var c = rig.Constellation;
            Assert.That(c.IncomeMPerMonth("mid", 3), Is.EqualTo(0));
            // Σ demand_b (1 − e^(−k_b n)) for the mid shell, n = 12.
            var analytic = 0.60 * (1 - Math.Exp(-0.07 * 12)) + 1.30 * (1 - Math.Exp(-0.10 * 12)) + 0.50 * (1 - Math.Exp(-0.08 * 12));
            Assert.That(c.IncomeMPerMonth("mid", 12), Is.EqualTo(analytic).Within(1e-12));
            Assert.That(c.IncomeMPerMonth("mid", 30) - c.IncomeMPerMonth("mid", 29), Is.LessThan(c.IncomeMPerMonth("mid", 6) - c.IncomeMPerMonth("mid", 5)));
            Assert.That(c.IncomeMPerMonth("mid", 1000), Is.EqualTo(0.6 + 1.3 + 0.5).Within(1e-9), "full coverage pays the bands' demand, no more");
        }

        [Test]
        public void Dates_and_durations_are_exposed_in_days()
        {
            var rig = CompanyRig.YearOne();
            rig.Start("1");
            var meridian = rig.Jobs.Jobs().Single(j => j.Id == "meridian");
            Assert.That(meridian.DeadlineDay, Is.EqualTo(31 + 28 + 31 + 30 - 1), "end of April 2031");
            Assert.That(meridian.RivalBidDay, Is.EqualTo(31 + 28 - 1), "end of February");
            Assert.That(rig.FactoryAndPad.FactoryAndPad().RouteFlightHoldsPadDays, Is.EqualTo(14));
            rig.Calendar.ToDate(meridian.DeadlineDay, out var month, out var day);
            Assert.That((month, day), Is.EqualTo((3, 30)));
        }
    }
}

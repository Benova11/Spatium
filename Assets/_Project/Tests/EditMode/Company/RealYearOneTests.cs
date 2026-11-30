using System.Linq;
using NUnit.Framework;
using Spatium.Company.Commands;
using Spatium.Company.Flight;
using Spatium.Company.Rules;
using Spatium.Company.State;
using Spatium.Tests.EditMode.Company.Strategies;

namespace Spatium.Tests.EditMode.Company
{
    /// <summary>
    /// The real-numbers year (S8 T2, <c>RealYearOneScenario</c>) on the recorded stand-in: its rocket carries what the flight
    /// simulation proved, its opening jobs conflict as the paper year's do, the paper quirks are fixed (a changed rocket is not ready
    /// at once; the rival takes only what it can carry; "capable" is in kilograms), and a seed replays the same year within the stop
    /// budget. Expected payloads are the flown proofs' (Core <c>YearOneRocketNumbersTests</c>, 2026-11-29), not this code's output.
    /// </summary>
    public sealed class RealYearOneTests
    {
        static FlightSheet Sheet(string boosterEngine, int boosterSteps, string upperEngine, int upperSteps) =>
            new FlightSheet(new[] { new StageSheet(boosterEngine, 9, boosterSteps), new StageSheet(upperEngine, 1, upperSteps) }, "std");

        [Test]
        public void The_starting_rocket_carries_what_the_simulation_proved()
        {
            var rig = CompanyRig.Real();
            var s = rig.Start("1");
            var wren = rig.Mapper.ToFlight(s.Designs[0].Sheet);
            Assert.That(rig.Scenario.Names.LaunchSiteLatitudeDeg, Is.EqualTo(28.5), "the built site's latitude");
            // Flown proofs, 200 km circular from 28.5° N: 11.44 t due east, 8.58 t polar. The stand-in is anchored on them.
            Assert.That(rig.Estimator.MaxPayloadKg(wren, "leo"), Is.EqualTo(11440).Within(0.01 * 11440));
            Assert.That(rig.Estimator.MaxPayloadKg(wren, "polar"), Is.EqualTo(8580).Within(0.01 * 8580));
            // 400 t on the pad on nine 850 kN engines at 300/327 of their vacuum thrust: thrust-to-weight 1.79 empty of payload.
            Assert.That(rig.Estimator.Estimate(wren, "leo", 0).LiftoffThrustToWeight, Is.EqualTo(9 * 850000.0 * 300 / 327 / (390000 * 9.82)).Within(0.01));
        }

        /// <summary>
        /// A second flown proof the stand-in was not anchored on: Torch ×9 on 48 m under a Vela on 12 m carried 18.94 t due east and
        /// 14.95 t to polar orbit. The recorded estimate with the starting rocket's allowance must be within the estimate's own tenth.
        /// </summary>
        [Test]
        public void A_stretched_rocket_with_a_second_engine_line_is_within_a_tenth_of_its_flown_proof()
        {
            var rig = CompanyRig.Real();
            var stretched = Sheet("torch", 3, "vela", 2);
            Assert.That(rig.Estimator.MaxPayloadKg(stretched, "leo"), Is.EqualTo(18940).Within(0.10 * 18940));
            Assert.That(rig.Estimator.MaxPayloadKg(stretched, "polar"), Is.EqualTo(14950).Within(0.10 * 14950));
        }

        [Test]
        public void High_orbit_costs_the_transfer_burn_on_top_of_low_orbit()
        {
            var rig = CompanyRig.Real();
            var wren = Sheet("torch", 2, "torch", 1);
            // Vis-viva by hand: 200 km circular 7 788 m/s; perigee of a 200 × 35 786 km orbit 10 245 m/s.
            var burn = rig.Estimator.Estimate(wren, "leo", 2000).SpeedToSpareMs - rig.Estimator.Estimate(wren, "high", 2000).SpeedToSpareMs;
            Assert.That(burn, Is.EqualTo(10245 - 7788).Within(3));
        }

        [Test]
        public void The_three_opening_jobs_conflict_as_in_the_paper_year()
        {
            var rig = CompanyRig.Real();
            var s = rig.Start("1");
            FitReadout Fit(string jobId)
            {
                var j = rig.Scenario.Job(jobId);
                return rig.Fit.Fit(s, s.Designs[0], j.DestinationId, j.PayloadKg, j.FairingId);
            }

            Assert.That(Fit("lattice1").State, Is.EqualTo(FitState.Fits), "easy");
            Assert.That(Fit("lattice1").SpareKg, Is.GreaterThan(2000), "with room to spare");
            Assert.That(rig.Scenario.Job("lattice1").PayM, Is.LessThan(rig.Scenario.Job("meridian").PayM), "and it pays least");
            Assert.That(Fit("meridian").State, Is.EqualTo(FitState.Marginal), "the site's latitude makes the polar job marginal");
            var meridian = rig.Scenario.Job("meridian");
            Assert.That(rig.Fit.Fit(s, s.Designs[0], "leo", meridian.PayloadKg, meridian.FairingId).State, Is.EqualTo(FitState.Fits), "the same load due east would fit");
            Assert.That(Fit("halo").State, Is.EqualTo(FitState.CannotReach), "just beyond the rocket as built");
            Assert.That(rig.Chief.Propose(s, "d1", new ProposalTarget("high", rig.Scenario.Job("halo").PayloadKg, "std")).Any(p => p.Found), "but within the sheet");
        }

        [Test]
        public void The_company_starts_with_cash_for_two_failures_and_not_three()
        {
            var rig = CompanyRig.Real();
            var s = rig.Start("1");
            var rocket = rig.Cost.Cost(s, s.Designs[0].Sheet).TotalM;
            Assert.That(s.CashM, Is.GreaterThan(2 * rocket));
            Assert.That(s.CashM, Is.LessThan(3 * rocket));
        }

        [Test]
        public void A_changed_rocket_is_not_ready_at_once_and_an_engine_swap_takes_longer_and_costs_more()
        {
            var rig = CompanyRig.Real();
            var s = rig.Start("1");
            var design = rig.Scenario.Tunables.Design;
            var wren = s.Designs[0].Sheet;
            var stretch = wren.Copy();
            stretch.Booster.TankSteps += 1;
            var swap = wren.Copy();
            swap.Upper.EngineId = "vela";
            Assert.That(rig.Office.ChangeCost(wren, stretch).RefitMonths, Is.EqualTo(design.RefitMonths).And.GreaterThan(0));
            Assert.That(rig.Office.ChangeCost(wren, swap).RefitMonths, Is.EqualTo(design.RefitMonthsNewEngine).And.GreaterThan(design.RefitMonths));
            Assert.That(rig.Office.ChangeCost(wren, stretch).CostM, Is.EqualTo(design.BlockBaseM + design.BlockPerFieldM).Within(1e-9));
            Assert.That(rig.Office.ChangeCost(wren, swap).CostM, Is.EqualTo(design.BlockBaseM + design.EngineSwapM).Within(1e-9), "the swap is the dearer change");
            Assert.That(design.EngineSwapM, Is.GreaterThan(design.BlockPerFieldM));

            rig.State.EngineLine("vela").Qualified = true;
            var cash = rig.State.CashM;
            Assert.That(rig.Do(new SignJob("lattice1")).Accepted);
            Assert.That(rig.Do(new CommitDesignBlock("d1", swap)).Accepted);
            Assert.That(rig.State.CashM, Is.EqualTo(cash - rig.Office.ChangeCost(wren, swap).CostM).Within(1e-9), "the swap is paid for when it is ordered");
            Assert.That(rig.State.Designs[0].ReadyMonth, Is.EqualTo(design.RefitMonthsNewEngine));
            var entry = rig.State.Manifest.First(e => e.JobIds.Contains("lattice1")).Id;
            var refused = rig.Do(new GoForLaunch(entry));
            Assert.That(refused.Accepted, Is.False, "a rocket is in the factory, but the block is in refit");
            Assert.That(refused.Reasons.Any(r => r.Contains("refitted")), string.Join(" ", refused.Reasons));
            for (var m = 0; m < design.RefitMonthsNewEngine; m++)
                Assert.That(rig.Do(new EndMonth()).Accepted);
            Assert.That(rig.State.Events.Any(e => e.Type == CompanyEventType.DesignReady && e.Month == design.RefitMonthsNewEngine), "the month it is ready opens with the stop");
        }

        [Test]
        public void The_rival_does_not_take_a_job_its_rocket_cannot_carry()
        {
            var rig = CompanyRig.Real();
            rig.Start("1");
            var weather = rig.Scenario.Job("weather");
            var reach = rig.Scenario.Rival.Reach.First(r => r.DestinationId == weather.DestinationId).MaxPayloadKg;
            Assert.That(weather.PayloadKg, Is.GreaterThan(reach), "the scenario's weather satellite is beyond the rival's polar reach");

            // Nobody signs it: the rival's bid date passes and it is still open; at its deadline it closes without a provider.
            while (rig.State.Month <= weather.RivalBidMonth)
                Assert.That(rig.Do(new EndMonth()).Accepted);
            Assert.That(rig.State.Job("weather").Status, Is.EqualTo(JobStatus.Open));
            Assert.That(rig.State.Job("tern").Status, Is.EqualTo(JobStatus.RivalSigned).Or.EqualTo(JobStatus.RivalDelivered), "what it can carry, it took");

            // You sign it and miss it: the customer walks away instead of moving to a rocket that cannot lift the satellite.
            Assert.That(rig.Do(new SignJob("weather")).Accepted);
            foreach (var e in rig.State.Manifest.ToArray())
                rig.Do(new RemoveManifestEntry(e.Id));
            while (rig.State.Month <= weather.DeadlineMonth && rig.State.Outcome == CompanyOutcome.Running)
            {
                foreach (var e in rig.State.Manifest.ToArray())
                    rig.Do(new SetManifestHold(e.Id, ManifestHold.Held));
                Assert.That(rig.Do(new EndMonth()).Accepted);
            }
            Assert.That(rig.State.Job("weather").Status, Is.EqualTo(JobStatus.Lost));
            Assert.That(rig.State.Job("weather").PenaltyPaidM, Is.GreaterThan(0));
        }

        [Test]
        public void A_price_cut_does_not_tempt_a_customer_the_rival_cannot_fly()
        {
            var rig = CompanyRig.Real();
            rig.Start("1");
            var cut = rig.Scenario.Tunables.Jobs.UndercutMonth;
            // Hold only Halo when the price cut comes: high orbit is beyond the rival until its new upper stage has flown (July at best),
            // so in May it can still take it for later — but a job past its reach in mass is never asked about.
            var s = rig.State;
            var halo = s.Job("halo");
            Assert.That(rig.Rival.CouldTake(s, halo, cut), Is.True, "it would fly Halo once its upper stage exists");
            var heavy = new JobState { JobId = "weather", Status = JobStatus.Signed };
            Assert.That(rig.Rival.CouldTake(s, heavy, cut), Is.False);
            Assert.That(rig.Rival.TryTake(s, heavy, cut), Is.False);
            Assert.That(heavy.Status, Is.EqualTo(JobStatus.Signed), "untouched");
        }

        [Test]
        public void Capable_is_measured_in_payload_to_the_destination_even_at_the_top_of_the_ladder()
        {
            var rig = CompanyRig.Real();
            var s = rig.Start("1");
            var capable = rig.Chief.Propose(s, "d1", new ProposalTarget("high", 2900, "std")).First(p => p.Tag == ProposalTag.Capable);
            Assert.That(capable.Found);
            Assert.That(capable.NextDestinationId, Is.EqualTo("high"));
            Assert.That(capable.NextValue, Is.EqualTo(rig.Estimator.MaxPayloadKg(rig.Mapper.ToFlight(capable.Sheet), "high")).Within(1e-6), "kilograms to high orbit");
            Assert.That(capable.NextValue, Is.GreaterThan(2900), "not the few hundred m/s of speed to spare the paper game scores here");
        }

        [Test]
        public void The_same_seed_replays_the_same_real_numbers_year()
        {
            var rig = CompanyRig.Real();
            var a = rig.Walker.Hash(new StrategyBot(RealYearStrategies.EngineeringLed()).Play(rig, "42"));
            var again = CompanyRig.Real();
            var b = again.Walker.Hash(new StrategyBot(RealYearStrategies.EngineeringLed()).Play(again, "42"));
            Assert.That(b, Is.EqualTo(a));
            Assert.That(again.Walker.Hash(new StrategyBot(RealYearStrategies.EngineeringLed()).Play(again, "43")), Is.Not.EqualTo(a), "a different seed is a different year");
        }

        /// <summary>
        /// The real-numbers golden year: seed "year-one", the engineering-led strategy. As <see cref="DeterminismTests"/>' fingerprint, a
        /// deliberate change detector (update it with the rule or number that moved it) — and the stop budget: the UX spec asks for
        /// about twelve stops in a year; this one must stay between 9 and 15.
        /// </summary>
        /// <para>S8 T1: moved from 13702223189823881529 on purpose — the state gained its proof records (<c>CompanyState.Proofs</c>). Hashed
        /// without that one field the year is the old fingerprint exactly: nothing else moved.</para>
        /// <para>S8 T5: moved from 9718638446987285669 on purpose — a proof record holds its verdict as a kind and numbers (gate-4 S8: five
        /// new fields). Hashed without them the year is the old fingerprint exactly: nothing else moved.</para>
        /// <para>S8 T10: moved from 6832635434866879589 on purpose — a flight record gained two notes of the app's (<c>Watched</c>,
        /// <c>Filed</c>: gate-4 B-3). Hashed without the two fields the year is the old fingerprint exactly: nothing else moved.</para>
        /// <para>S8 T4: moved from 7662931370517861733 on purpose — a job's state gained <c>Declined</c> (decline is a command now). Hashed
        /// without the field the year is the old fingerprint exactly: nothing else moved (the bots decline nothing).</para>
        /// <para>S8 T7: moved from 8339535193740247749 on purpose — a signed job on a flight planned after its deadline now raises the
        /// deadline's warning (gate-4 C-B1). The engineering-led bot signs five jobs onto late slots and misses three: the year gained
        /// eight <c>DeadlineSoon</c> events (51 → 59) and two stop days (13 → 15: 1 Aug and 1 Nov). With the new rule switched off the
        /// year is the old fingerprint exactly; cash, flights and decisions are the same either way (142.642 M, 8, 44).</para>
        const ulong RealGoldenFingerprint = 14639719037945860662UL;

        [Test]
        public void The_real_numbers_golden_year_is_unchanged_and_stops_about_twelve_times()
        {
            var rig = CompanyRig.Real();
            var s = new StrategyBot(RealYearStrategies.EngineeringLed()).Play(rig, "year-one");
            var hash = rig.Walker.RoundedHash(s, 1e-6);
            var stops = YearResult.StopCount(s);
            TestContext.WriteLine($"real golden: {hash}UL, cash {s.CashM:0.000} M, {s.Flights.Count} flights, {s.Decisions.Count} decisions, {stops} stops ({s.Events.Count} events), outcome {s.Outcome}");
            foreach (var day in s.Events.Where(e => e.StopsByDefault).GroupBy(e => e.DayOfYear).OrderBy(g => g.Key))
                TestContext.WriteLine($"  day {day.Key,3}: {string.Join(" + ", day.Select(e => e.Type.ToString()).Distinct())}");
            Assert.That(s.Outcome, Is.EqualTo(CompanyOutcome.YearEnded));
            Assert.That(stops, Is.InRange(9, 15));
            Assert.That(hash, Is.EqualTo(RealGoldenFingerprint), "change detector: the year replayed differently — if a rule or number changed on purpose, update RealGoldenFingerprint in the same commit");
        }
    }
}

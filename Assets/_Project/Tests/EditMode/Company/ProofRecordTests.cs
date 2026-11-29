using System.Linq;
using NUnit.Framework;
using Spatium.Company.Commands;
using Spatium.Company.Flight;
using Spatium.Company.Rules;
using Spatium.Company.Scenarios;
using Spatium.Company.State;

namespace Spatium.Tests.EditMode.Company
{
    /// <summary>
    /// The proof records (S8 T1, gate-4 S5): a proof arrives as a command and replays from the log; the readers' numbers move from the
    /// instant estimate to the proof and nothing else moves; a record made for another sheet or on other data is seen to be stale; money
    /// waits for a proof where it must.
    /// </summary>
    public sealed class ProofRecordTests
    {
        /// <summary>The paper estimator under another data identity: the flight side after its parts or site changed.</summary>
        sealed class Relabelled : IFlightEstimator
        {
            readonly IFlightEstimator _inner;

            public Relabelled(IFlightEstimator inner) => _inner = inner;

            public string Label = "paper-1";
            public string ModelId => Label;
            public bool Proves(string destinationId) => _inner.Proves(destinationId);
            public string Problem = string.Empty;
            public string BuildProblem(FlightSheet sheet) => Problem;
            public FlightEstimate Estimate(FlightSheet sheet, string destinationId, double payloadKg) => _inner.Estimate(sheet, destinationId, payloadKg);
            public double MaxPayloadKg(FlightSheet sheet, string destinationId) => _inner.MaxPayloadKg(sheet, destinationId);
            public double PayloadWithMarginKg(FlightSheet sheet, string destinationId, double speedToSpareMs) => _inner.PayloadWithMarginKg(sheet, destinationId, speedToSpareMs);
            public double ShortfallChance(FlightSheet sheet, string destinationId, double payloadKg, double needed) => _inner.ShortfallChance(sheet, destinationId, payloadKg, needed);
        }

        static CompanyRig Unproven() => new CompanyRig(new PaperYearOneScenario()) { ProvesAtOnce = false };

        static DesignSheet Stretched(DesignSheet sheet)
        {
            var copy = sheet.Copy();
            copy.Upper.TankSteps += 1;
            return copy;
        }

        /// <summary>A proof that found the design carries <paramref name="payloadKg"/> to the ticket's destination, with a program to fly again.</summary>
        static ProofReport Found(ProofTicket ticket, double payloadKg) => new ProofReport(ticket.Fingerprint, ticket.DestinationId, true, payloadKg, 1000, 42, 0.012,
            3500, new ProofProgramSettings(35, 0.07, 40000, 200000, 1.5708, 1000), ProofVerdict.Flies, 86);

        static ProofTicket Ticket(CompanyRig rig, string destinationId) => rig.ProofQueue.Pending(rig.State).Single(t => t.DestinationId == destinationId);

        [Test]
        public void A_command_log_with_proofs_replays_to_the_same_state_bit_for_bit()
        {
            var rig = Unproven();
            rig.Start("5");
            var polar = Ticket(rig, "polar");
            Assert.That(rig.Do(new AcceptProof(Found(polar, 1111))).Accepted);
            Assert.That(rig.Do(new AcceptProof(Found(Ticket(rig, "leo"), 1444))).Accepted);
            Assert.That(rig.Do(new SignJob("meridian")).Accepted);
            Assert.That(rig.Do(new RequestProof("d1", Stretched(rig.State.Designs[0].Sheet))).Accepted);
            Assert.That(rig.Do(new AcceptProof(Found(Ticket(rig, "polar"), 1333))).Accepted);
            Assert.That(rig.Do(new CommitDesignBlock("d1", Stretched(rig.State.Designs[0].Sheet))).Accepted);
            Assert.That(rig.Do(new EndMonth()).Accepted);

            var replay = Unproven();
            replay.Start("5");
            foreach (var c in rig.Session.History)
                Assert.That(replay.Do(c).Accepted, c.Describe());
            Assert.That(replay.Walker.Hash(replay.State), Is.EqualTo(rig.Walker.Hash(rig.State)));
            Assert.That(rig.Do(new AcceptProof(Found(polar, 1111))).Accepted, Is.False, "a proof is taken in once");
        }

        [Test]
        public void A_proof_coming_in_changes_the_readers_numbers_and_nothing_else()
        {
            var rig = Unproven();
            var before = rig.Start("5");
            var wren = rig.Mapper.ToFlight(before.Designs[0].Sheet);
            var estimate = rig.Estimator.MaxPayloadKg(wren, "polar");
            Assert.That(rig.Performance.Standing(before, wren, "polar").Basis, Is.EqualTo(PerformanceBasis.Awaited));
            Assert.That(rig.Performance.MaxPayloadKg(before, wren, "polar"), Is.EqualTo(estimate), "provisional: the instant estimate");
            var marginBefore = rig.Performance.Estimate(before, wren, "polar", 1000).SpeedToSpareMs;
            var safeBefore = rig.Performance.PayloadWithMarginKg(before, wren, "polar", 150);

            var proven = 0.9 * estimate;
            Assert.That(rig.Do(new AcceptProof(Found(Ticket(rig, "polar"), proven))).Accepted);
            var after = rig.State;

            var standing = rig.Performance.Standing(after, wren, "polar");
            Assert.That(standing.Basis, Is.EqualTo(PerformanceBasis.Proven));
            Assert.That(standing.EstimatePayloadKg, Is.EqualTo(estimate), "the hall's figure stays beside the proof's");
            Assert.That(rig.Performance.MaxPayloadKg(after, wren, "polar"), Is.EqualTo(proven));
            // The proven curve is the estimate's moved down to meet zero at the proven payload: nothing to spare there, less than before below it.
            Assert.That(rig.Performance.Estimate(after, wren, "polar", proven).SpeedToSpareMs, Is.EqualTo(0).Within(0.5));
            Assert.That(rig.Performance.Estimate(after, wren, "polar", 1000).SpeedToSpareMs, Is.LessThan(marginBefore));
            Assert.That(rig.Performance.PayloadWithMarginKg(after, wren, "polar", 150), Is.LessThan(safeBefore).And.LessThan(proven));
            Assert.That(rig.Performance.ShortfallChance(after, wren, "polar", proven), Is.GreaterThan(rig.Estimator.ShortfallChance(wren, "polar", proven, 0)));
            Assert.That(rig.Cost.CostPerKg(after, after.Designs[0].Sheet, "polar"), Is.GreaterThan(rig.Cost.CostPerKg(before, before.Designs[0].Sheet, "polar")));
            Assert.That(rig.Performance.MaxPayloadKg(after, wren, "leo"), Is.EqualTo(rig.Estimator.MaxPayloadKg(wren, "leo")), "the other destination is untouched");

            // Nothing but the record moved: with the records set aside the two states are the same, and no decision was logged.
            var a = rig.Walker.Copy(before);
            var b = rig.Walker.Copy(after);
            a.Proofs.Clear();
            b.Proofs.Clear();
            Assert.That(rig.Walker.Hash(b), Is.EqualTo(rig.Walker.Hash(a)));
            Assert.That(after.Proofs.Count, Is.EqualTo(before.Proofs.Count));
        }

        [Test]
        public void A_proof_that_agrees_with_the_estimate_leaves_every_number_the_estimates()
        {
            var rig = Unproven();
            var s = rig.Start("5");
            var wren = rig.Mapper.ToFlight(s.Designs[0].Sheet);
            rig.AcceptPendingProofs();
            s = rig.State;
            Assert.That(rig.Performance.Standing(s, wren, "polar").Basis, Is.EqualTo(PerformanceBasis.Proven));
            foreach (var payload in new[] { 0.0, 600, 1150, 1400 })
            {
                var e = rig.Estimator.Estimate(wren, "polar", payload);
                var p = rig.Performance.Estimate(s, wren, "polar", payload);
                Assert.That(p.SpeedToSpareMs, Is.EqualTo(e.SpeedToSpareMs));
                Assert.That(p.ReserveFraction, Is.EqualTo(e.ReserveFraction));
                Assert.That(rig.Performance.ShortfallChance(s, wren, "polar", payload), Is.EqualTo(rig.Estimator.ShortfallChance(wren, "polar", payload, 0)));
            }
            Assert.That(rig.Performance.PayloadWithMarginKg(s, wren, "polar", 150), Is.EqualTo(rig.Estimator.PayloadWithMarginKg(wren, "polar", 150)));
            Assert.That(rig.Performance.MaxPayloadKg(s, wren, "polar"), Is.EqualTo(rig.Estimator.MaxPayloadKg(wren, "polar")));
        }

        [Test]
        public void A_proof_is_stale_after_the_sheet_or_the_flight_sides_data_changes()
        {
            Relabelled flightSide = null;
            var rig = new CompanyRig(new PaperYearOneScenario(), null, inner => flightSide = new Relabelled(inner));
            rig.Start("5");
            var d1 = rig.State.Designs[0];
            Assert.That(rig.Performance.StandingOf(rig.State, d1, "polar").Basis, Is.EqualTo(PerformanceBasis.Proven));
            Assert.That(rig.ProofQueue.DesignsToRequest(rig.State), Is.Empty);

            // The sheet edited under the record (an edited save): the block's proof no longer answers for it.
            var edited = rig.Walker.Copy(rig.State);
            edited.Designs[0].Sheet.Upper.TankSteps += 1;
            Assert.That(rig.Performance.StandingOf(edited, edited.Designs[0], "polar").Basis, Is.EqualTo(PerformanceBasis.Stale));
            Assert.That(rig.Performance.MaxPayloadKg(edited, rig.Mapper.ToFlight(edited.Designs[0].Sheet), "polar"),
                Is.EqualTo(rig.Estimator.MaxPayloadKg(rig.Mapper.ToFlight(edited.Designs[0].Sheet), "polar")), "a stale design reads the instant estimate");
            Assert.That(rig.ProofQueue.DesignsToRequest(edited), Is.EqualTo(new[] { "d1" }));

            // The flight side's data changed (new parts, another site): every record made on the old data is stale, and asking again mends it.
            flightSide.Label = "paper-2";
            Assert.That(rig.Performance.StandingOf(rig.State, d1, "polar").Basis, Is.EqualTo(PerformanceBasis.Stale));
            Assert.That(rig.ProofQueue.DesignsToRequest(rig.State), Is.EqualTo(new[] { "d1" }));
            Assert.That(rig.Do(new RequestProof("d1", d1.Sheet)).Accepted);
            Assert.That(rig.Performance.StandingOf(rig.State, rig.State.Designs[0], "polar").Basis, Is.EqualTo(PerformanceBasis.Proven), "the rig proved it again at once");
        }

        [Test]
        public void A_sheet_the_parts_cannot_build_is_refused_with_the_flight_sides_reason()
        {
            Relabelled flightSide = null;
            var rig = new CompanyRig(new PaperYearOneScenario(), null, inner => flightSide = new Relabelled(inner));
            rig.Start("5");
            flightSide.Problem = "the thrust structure takes 1, 4, 5, 8 or 9 engines, not 7";
            var cash = rig.State.CashM;
            var result = rig.Do(new CommitDesignBlock("d1", Stretched(rig.State.Designs[0].Sheet)));
            Assert.That(result.Accepted, Is.False);
            Assert.That(result.Reasons, Has.Some.Contains("cannot be built").And.Contains("not 7"));
            Assert.That(rig.State.CashM, Is.EqualTo(cash), "nothing was paid");
            Assert.That(rig.Desk.Draft("d1", Stretched(rig.State.Designs[0].Sheet), null).SheetProblems, Has.Some.Contains("cannot be built"));
        }

        [Test]
        public void A_new_block_starts_on_the_estimate_and_its_old_proof_does_not_answer_for_it()
        {
            var rig = CompanyRig.Paper();
            rig.Start("5");
            rig.ProvesAtOnce = false;
            var block2 = Stretched(rig.State.Designs[0].Sheet);
            Assert.That(rig.Do(new CommitDesignBlock("d1", block2)).Accepted);
            var d1 = rig.State.Designs[0];
            var standing = rig.Performance.StandingOf(rig.State, d1, "polar");
            Assert.That(standing.Basis, Is.EqualTo(PerformanceBasis.Awaited));
            Assert.That(standing.PayloadKg, Is.EqualTo(rig.Estimator.MaxPayloadKg(rig.Mapper.ToFlight(block2), "polar")));
            Assert.That(rig.ProofQueue.Pending(rig.State).Select(t => t.DestinationId), Is.EquivalentTo(rig.Scenario.Destinations.Select(d => d.Id)), "one per destination");
            Assert.That(rig.ProofQueue.Pending(rig.State).All(t => t.DesignId == "d1" && t.Block == 2));
        }

        [Test]
        public void A_first_flight_waits_for_its_proof_and_a_refused_design_does_not_fly()
        {
            var rig = Unproven();
            rig.Start("1");
            Assert.That(rig.Do(new SignJob("meridian")).Accepted, "a job is signed on the estimate");
            var entry = rig.State.Manifest.First(e => e.JobIds.Contains("meridian")).Id;
            var go = rig.Do(new GoForLaunch(entry));
            Assert.That(go.Accepted, Is.False, "the first flight to polar orbit has no proof yet");
            Assert.That(go.Reasons, Has.Some.Contains("still being proven"));

            var refusal = new ProofReport(Ticket(rig, "polar").Fingerprint, "polar", false, 0, 1000, -120, -0.03, 3500, ProofProgramSettings.None,
                new ProofVerdict(ProofVerdictKind.NotEnoughSpeed, 120, 0, 0, 2, string.Empty), 78);
            Assert.That(rig.Do(new AcceptProof(refusal)).Accepted);
            go = rig.Do(new GoForLaunch(rig.State.Manifest.FirstOrDefault(e => e.JobIds.Contains("meridian"))?.Id ?? entry));
            Assert.That(go.Accepted, Is.False);
            var wren = rig.Mapper.ToFlight(rig.State.Designs[0].Sheet);
            Assert.That(rig.Performance.MaxPayloadKg(rig.State, wren, "polar"), Is.EqualTo(0));
            Assert.That(rig.Fit.Fit(rig.State, rig.State.Designs[0], "polar", 1150, "std").State, Is.EqualTo(FitState.CannotReach));
            // The verdict is kept as a kind and its numbers (gate-4 S8): the screens word it, the save holds no sentence.
            var verdict = rig.Performance.Standing(rig.State, wren, "polar").Verdict;
            Assert.That(verdict.Kind, Is.EqualTo(ProofVerdictKind.NotEnoughSpeed));
            Assert.That(verdict.ShortByMs, Is.EqualTo(120));
            Assert.That(rig.State.Proofs.Single(p => p.DestinationId == "polar" && p.Status == ProofStatus.Refused).Reason, Is.Empty);
        }

        [Test]
        public void A_draft_whose_proof_is_withdrawn_is_nobodys_work_and_a_built_blocks_proof_cannot_be_withdrawn()
        {
            var rig = Unproven();
            rig.Start("5");
            var draft = Stretched(rig.State.Designs[0].Sheet);
            Assert.That(rig.Do(new RequestProof("d1", draft)).Accepted);
            Assert.That(rig.ProofQueue.Pending(rig.State).Count(t => t.Block == 2), Is.GreaterThan(0));

            Assert.That(rig.Do(new WithdrawProof("d1", draft)).Accepted);
            Assert.That(rig.ProofQueue.Pending(rig.State).Any(t => t.Block == 2), Is.False, "nobody flies a draft the player took back");
            Assert.That(rig.Do(new WithdrawProof("d1", draft)).Accepted, Is.False, "nothing is awaited any more");

            var built = rig.ProofQueue.Pending(rig.State).Count;
            Assert.That(built, Is.GreaterThan(0), "the block as built still awaits its own proofs");
            Assert.That(rig.Do(new WithdrawProof("d1", rig.State.Designs[0].Sheet)).Accepted, Is.False);
            Assert.That(rig.ProofQueue.Pending(rig.State).Count, Is.EqualTo(built));
        }

        [Test]
        public void A_route_opens_on_a_proven_first_flight()
        {
            var rig = CompanyRig.Paper();
            rig.Start("1");
            Assert.That(rig.State.Designs[0].Proven, Has.No.Member("polar"));
            Assert.That(rig.Do(new SignJob("meridian")).Accepted);
            var entry = rig.State.Manifest.First(e => e.JobIds.Contains("meridian")).Id;
            Assert.That(rig.Do(new GoForLaunch(entry)).Accepted, "seed 1 flies Meridian (PaperPortTests)");
            Assert.That(rig.State.Flights.Last().Succeeded);
            Assert.That(rig.State.Designs[0].Proven, Has.Member("polar"));
        }
    }
}

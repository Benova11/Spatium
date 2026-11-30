using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Spatium.Company.Commands;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;

namespace Spatium.Tests.EditMode.Company
{
    /// <summary>
    /// The session and the run as the app uses them (S8 T3): undo goes back one decision of the player's and keeps the flight side's
    /// reports (gate-4 S2), a restored year is taken up where it stood, stale proof records are nobody's work (gate-4 S5), and "run to
    /// the next event" presents the year's stops one halt a day without ever running past one.
    /// </summary>
    public sealed class SessionAndRunTests
    {
        static string FirstOpenJob(CompanyRig rig) => rig.Jobs.Jobs().First(j => j.Status == JobStatus.Open).Id;

        [Test]
        public void Undo_takes_back_the_players_last_decision_and_keeps_the_proofs_that_came_in_after_it()
        {
            CompanyRig rig = CompanyRig.Real();
            rig.ProvesAtOnce = false;
            rig.Start("undo");
            string job = FirstOpenJob(rig);
            Assert.That(rig.Do(new SignJob(job)).Accepted);
            rig.AcceptPendingProofs();
            Assert.That(rig.Session.History[rig.Session.History.Count - 1].Source, Is.EqualTo(CommandSource.FlightSide), "a proof came in after the decision");
            int proofs = rig.Session.History.Count(c => c.Source == CommandSource.FlightSide);
            Assert.That(proofs, Is.GreaterThan(0));

            Assert.That(rig.Session.Undo(), Is.True);

            Assert.That(rig.State.Jobs.First(j => j.JobId == job).Status, Is.EqualTo(JobStatus.Open), "the signing is undone, not the proof");
            Assert.That(rig.Session.History.Any(c => c is SignJob), Is.False);
            Assert.That(rig.Session.History.Count(c => c.Source == CommandSource.FlightSide), Is.EqualTo(proofs), "the reports are applied again");
            Assert.That(rig.ProofQueue.Pending(rig.State), Is.Empty, "and their records stay proven");
            Assert.That(rig.Session.Undo(), Is.False, "no decision is left to undo: a proof alone is not one");
        }

        /// <summary>
        /// Gate-4 A-S2: what the app does on its own is in the log and is no decision. A proof asked for and then stopped on the desk:
        /// Undo takes back the asking — the year is the one before it — and never the stopping, which would bring the proof back to be
        /// flown. A flight noted as watched after a decision: Undo takes back the decision, and the note is still there.
        /// </summary>
        [Test]
        public void Undo_takes_back_a_decision_and_never_the_apps_own_bookkeeping_in_its_place()
        {
            CompanyRig rig = CompanyRig.Real();
            rig.ProvesAtOnce = false;
            rig.Start("undo-app");
            ulong before = rig.Walker.Hash(rig.State);
            int awaited = rig.ProofQueue.Pending(rig.State).Count;
            DesignSheet draft = rig.State.Design("d1").Sheet.Copy();
            draft.Upper.TankSteps += 1;
            Assert.That(rig.Do(new RequestProof("d1", draft)).Accepted);
            Assert.That(rig.Do(new WithdrawProof("d1", draft)).Accepted);
            Assert.That(rig.Session.History[rig.Session.History.Count - 1].Source, Is.EqualTo(CommandSource.App));

            Assert.That(rig.Session.Undo(), Is.True);
            Assert.That(rig.ProofQueue.Pending(rig.State).Count, Is.EqualTo(awaited), "the stopped proof did not come back");
            Assert.That(rig.Walker.Hash(rig.State), Is.EqualTo(before), "the year before the proof was asked for");

            Assert.That(rig.State.Flights, Is.Not.Empty, "the opening flight is in the books");
            int flight = rig.State.Flights[0].Number;
            string job = FirstOpenJob(rig);
            Assert.That(rig.Do(new SignJob(job)).Accepted);
            Assert.That(rig.Do(new MarkFlightWatched(flight)).Accepted);
            Assert.That(rig.State.Decisions.Count, Is.EqualTo(1), "the note is not in the decision log");

            Assert.That(rig.Session.Undo(), Is.True);
            Assert.That(rig.State.Jobs.First(j => j.JobId == job).Status, Is.EqualTo(JobStatus.Open), "the signing is undone");
            Assert.That(rig.State.Flights[0].Watched, Is.True, "and the flight is still noted as watched");
            Assert.That(rig.Session.Undo(), Is.False, "no decision is left");
        }

        [Test]
        public void A_restored_year_is_taken_up_where_it_stood_and_undo_goes_back_no_further()
        {
            CompanyRig played = CompanyRig.Real();
            played.Start("restore");
            played.Do(new SignJob(FirstOpenJob(played)));
            played.Do(new EndMonth());
            CompanyState saved = played.Walker.Copy(played.State);
            ulong hash = played.Walker.Hash(saved);

            CompanyRig rig = CompanyRig.Real();
            rig.Session.Restore(saved);
            Assert.That(rig.Walker.Hash(rig.State), Is.EqualTo(hash));
            Assert.That(rig.Session.Undo(), Is.False, "nothing was decided since the load");

            // The same decisions from the restored state and from the played one give the same year.
            Assert.That(rig.Do(new EndMonth()).Accepted);
            Assert.That(played.Do(new EndMonth()).Accepted);
            Assert.That(rig.Walker.Hash(rig.State), Is.EqualTo(played.Walker.Hash(played.State)));

            Assert.That(rig.Session.Undo(), Is.True);
            Assert.That(rig.Walker.Hash(rig.State), Is.EqualTo(hash), "undo replays from the restored state");
        }

        [Test]
        public void A_proof_record_made_on_other_flight_side_data_is_not_handed_out_and_its_design_is_asked_again()
        {
            CompanyRig rig = CompanyRig.Real();
            rig.ProvesAtOnce = false;
            rig.Start("stale");
            int awaited = rig.ProofQueue.Pending(rig.State).Count;
            Assert.That(awaited, Is.GreaterThan(0));
            Assert.That(rig.ProofQueue.DesignsToRequest(rig.State), Is.Empty);

            // A save made on another build's parts: the records carry that model's fingerprint.
            foreach (DesignProof p in rig.State.Proofs)
            {
                p.Fingerprint = "another-model" + p.Fingerprint;
            }

            Assert.That(rig.ProofQueue.Pending(rig.State), Is.Empty, "nobody flies a proof whose answer no reader would find");
            Assert.That(rig.ProofQueue.DesignsToRequest(rig.State), Is.EqualTo(new[] { "d1" }));
            Assert.That(rig.Do(new RenewProofs("d1")).Accepted);
            Assert.That(rig.ProofQueue.Pending(rig.State).Count, Is.EqualTo(awaited), "asked again under today's fingerprint");
            Assert.That(rig.State.Decisions, Is.Empty, "by the proof service, not the player: no decision (gate-4 A-S2)");
        }

        [Test]
        public void Run_presents_the_years_stops_one_halt_a_day_and_never_runs_past_one()
        {
            CompanyRig rig = CompanyRig.Real();
            var run = new YearRun(rig.Session, rig.Source, rig.Walker);
            rig.Start("run");
            run.Begin(0);

            var halts = new List<StopHalt>();
            int presses = 0;
            while (!rig.State.IsOver() || run.Current.Waits)
            {
                Assert.That(++presses, Is.LessThan(400), "the year ends");
                StopHalt before = run.Current;
                if (before.Waits)
                {
                    halts.Add(before);
                    Assert.That(before.Events.Select(e => e.DayOfYear).Distinct().Count(), Is.EqualTo(1), "a halt is one day");
                    Assert.That(before.Events.All(e => e.StopsByDefault));
                }

                var probe = new YearRun(rig.Session, rig.Source, rig.Walker);
                probe.Begin(before.Waits ? before.LastNumber : run.EventsShown);
                bool anotherWaits = before.Waits && probe.Current.Waits;
                RunResult result = run.Run();
                if (anotherWaits)
                {
                    Assert.That(result.MonthsEnded, Is.EqualTo(0), "time ran while another halt was waiting");
                }

                if (result.Reasons.Count > 0)
                {
                    // The one thing that refuses a month's end: an open question. Answer it as a player would have to.
                    QuestionView question = rig.Events.Questions().First();
                    Assert.That(rig.Do(new AnswerQuestion(question.Id, question.Options[0])).Accepted);
                }
            }

            int stopping = rig.State.Events.Count(e => e.StopsByDefault);
            Assert.That(halts.Sum(h => h.Events.Count), Is.EqualTo(stopping), "every stopping event was presented, once");
            Assert.That(run.EventsShown, Is.GreaterThanOrEqualTo(rig.State.Events.Where(e => e.StopsByDefault).Max(e => e.Number)));
            Assert.That(halts.Count, Is.GreaterThanOrEqualTo(rig.State.Events.Where(e => e.StopsByDefault).Select(e => e.DayOfYear).Distinct().Count()));
            TestContext.WriteLine($"{presses} presses, {halts.Count} halts, {stopping} stopping events, outcome {rig.State.Outcome}");

            // A year taken up from a save halts where the saved one did.
            var resumed = new YearRun(rig.Session, rig.Source, rig.Walker);
            resumed.Begin(halts[halts.Count - 1].Events[0].Number - 1);
            Assert.That(resumed.Current.Events[0].Number, Is.EqualTo(halts[halts.Count - 1].Events[0].Number));
        }
    }
}

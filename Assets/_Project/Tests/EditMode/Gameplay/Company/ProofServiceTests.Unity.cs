using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Spatium.Company.Flight;
using Spatium.Company.Rules;
using Spatium.Company.State;
using Spatium.Gameplay.Company;
using Spatium.Gameplay.Company.Proving;
using Spatium.Services.Diagnostics;
using Spatium.Tests.EditMode.Company;
using UnityEngine.TestTools;

namespace Spatium.Tests.EditMode.Gameplay.Company
{
    /// <summary>
    /// The proof service's own rules (gate-4 S3, S4), on the real-numbers year with scripted flights behind <see cref="IProofFlights"/>
    /// (the recorded stand-in's answers, held, failed or cancelled as each test says). Unity only: the service is UniTask's.
    /// </summary>
    public sealed class ProofServiceTests
    {
        sealed class Log : ILogService
        {
            public readonly List<Exception> Exceptions = new List<Exception>();

            public void Info(string source, string message)
            {
            }

            public void Warning(string source, string message)
            {
            }

            public void Error(string source, string message)
            {
            }

            public void Exception(string source, Exception exception) => Exceptions.Add(exception);
        }

        /// <summary>Flights that answer with the rig's stand-in — at once, or when released; a destination can be made to throw.</summary>
        sealed class ScriptedFlights : IProofFlights
        {
            readonly CompanyRig _rig;
            public readonly List<string> Flown = new List<string>();
            public string Throws = string.Empty;
            public bool Holds;

            /// <summary>Flights stopped in the air.</summary>
            public int Stopped;
            TaskCompletionSource<bool> _gate;

            public ScriptedFlights(CompanyRig rig) => _rig = rig;

            public void Release() => _gate?.TrySetResult(true);

            public async Task<ProofReport> Prove(ProofTicket ticket, CancellationToken cancellation, IProgress<ProofActivity> progress)
            {
                Flown.Add(ticket.DestinationId);
                if (ticket.DestinationId == Throws)
                {
                    throw new InvalidOperationException("the flight could not be set up");
                }

                if (Holds)
                {
                    _gate = new TaskCompletionSource<bool>();
                    using (cancellation.Register(() => _gate.TrySetCanceled()))
                    {
                        try
                        {
                            await _gate.Task;
                        }
                        catch (OperationCanceledException)
                        {
                            Stopped++;
                            throw;
                        }
                    }
                }

                return _rig.ProofSource.Prove(ticket.Sheet, ticket.DestinationId, ticket.Fingerprint);
            }
        }

        /// <summary>Counts the saves asked for.</summary>
        sealed class Saves : Spatium.Gameplay.Company.Session.ICompanyAutosave
        {
            public int Requests;

            public void Request() => Requests++;
        }

        static (CompanyRig rig, ScriptedFlights flights, ProofService service, Log log) Service() => Service(new Saves());

        static (CompanyRig rig, ScriptedFlights flights, ProofService service, Log log) Service(Saves saves)
        {
            CompanyRig rig = CompanyRig.Real();
            rig.ProvesAtOnce = false;
            rig.Start("proofs");
            var flights = new ScriptedFlights(rig);
            var log = new Log();
            return (rig, flights, new ProofService(rig.Session, rig.Source, rig.ProofQueue, flights, saves, log), log);
        }

        static IEnumerator Until(Func<bool> done)
        {
            for (int i = 0; i < 2000 && !done(); i++)
            {
                yield return null;
            }

            Assert.That(done(), Is.True, "the task ended");
        }

        [UnityTest]
        public IEnumerator One_proof_that_cannot_be_flown_does_not_end_the_others_and_is_taken_up_by_the_next_run()
        {
            (CompanyRig rig, ScriptedFlights flights, ProofService service, Log log) = Service();
            flights.Throws = "leo";
            UniTask run = service.ProvePending(CancellationToken.None);
            yield return Until(() => run.Status != UniTaskStatus.Pending);

            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(log.Exceptions.Count, Is.EqualTo(1), "the failure is logged, once (the ticket is not tried again in the run)");
            Assert.That(rig.ProofQueue.Pending(rig.State).Select(t => t.DestinationId), Is.EqualTo(new[] { "leo" }), "the others were proven");
            Assert.That(flights.Flown.Count(d => d == "leo"), Is.EqualTo(1));

            flights.Throws = string.Empty;
            run = service.ProvePending(CancellationToken.None);
            yield return Until(() => run.Status != UniTaskStatus.Pending);
            Assert.That(rig.ProofQueue.Pending(rig.State), Is.Empty, "the next run takes it up");
            service.Dispose();
        }

        /// <summary>
        /// Gate-4 A-S1: the run is the service's. A caller's token ends that caller's wait and nothing else — whether it started the run
        /// or joined it — and the proofs are flown to the end for everyone still waiting.
        /// </summary>
        [UnityTest]
        public IEnumerator A_callers_token_ends_its_own_wait_and_never_the_run()
        {
            (CompanyRig rig, ScriptedFlights flights, ProofService service, _) = Service();
            flights.Holds = true;
            var first = new CancellationTokenSource();
            UniTask started = service.ProvePending(first.Token), joined = service.ProvePending(CancellationToken.None);
            yield return null;
            Assert.That(joined.Status, Is.EqualTo(UniTaskStatus.Pending));

            first.Cancel();
            yield return Until(() => started.Status != UniTaskStatus.Pending);
            Assert.That(started.Status, Is.EqualTo(UniTaskStatus.Canceled), "the caller stops waiting");
            yield return null;
            Assert.That(joined.Status, Is.EqualTo(UniTaskStatus.Pending), "the run it started flies on");
            Assert.That(service.Current.Running || rig.ProofQueue.Pending(rig.State).Count > 0, Is.True);

            flights.Holds = false;
            flights.Release();
            yield return Until(() => joined.Status != UniTaskStatus.Pending);
            Assert.That(joined.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(rig.ProofQueue.Pending(rig.State), Is.Empty, "every proof was flown");
            service.Dispose();
            first.Dispose();
        }

        /// <summary>
        /// Gate-4 A-S1: stopping a draft's proof takes its request back — nobody flies it later — and stops its flight when that is the
        /// one in the air; it never stops another proof's flight, nor the run: the block's own proofs are flown to the end.
        /// </summary>
        [UnityTest]
        public IEnumerator Withdrawing_a_drafts_proof_stops_its_flight_and_no_other()
        {
            (CompanyRig rig, ScriptedFlights flights, ProofService service, _) = Service();
            int built = rig.ProofQueue.Pending(rig.State).Count;
            Assert.That(built, Is.GreaterThan(1), "the block as built awaits its proofs");
            DesignSheet draft = rig.State.Design("d1").Sheet.Copy();
            draft.Upper.TankSteps += 1;

            // The draft is asked for while the block's own first proof is in the air (the queue is oldest first).
            flights.Holds = true;
            UniTask<IReadOnlyList<string>> proving = service.Prove("d1", draft, CancellationToken.None);
            yield return null;
            yield return null;
            Assert.That(flights.Flown.Count, Is.EqualTo(1));
            Assert.That(rig.ProofQueue.Pending(rig.State).Count, Is.GreaterThan(built), "the draft's proofs wait behind the block's");

            Assert.That(service.Withdraw("d1", draft), Is.Empty);
            Assert.That(rig.ProofQueue.Pending(rig.State).Count, Is.EqualTo(built), "the draft's records are gone");
            yield return null;
            Assert.That(flights.Stopped, Is.EqualTo(0), "the flight in the air is the block's: it is not stopped");
            Assert.That(proving.Status, Is.EqualTo(UniTaskStatus.Pending), "and the run goes on");

            flights.Holds = false;
            flights.Release();
            yield return Until(() => proving.Status != UniTaskStatus.Pending);
            Assert.That(proving.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(rig.ProofQueue.Pending(rig.State), Is.Empty, "the block's proofs were all flown");
            Assert.That(flights.Flown.Count, Is.EqualTo(built), "each once — the draft's never");

            // Asked again, and stopped while its own flight is in the air: that flight ends, and the run with nothing left to fly.
            flights.Holds = true;
            proving = service.Prove("d1", draft, CancellationToken.None);
            yield return null;
            yield return null;
            Assert.That(flights.Flown.Count, Is.EqualTo(built + 1), "the draft's first proof is flying");
            Assert.That(service.Withdraw("d1", draft), Is.Empty);
            yield return Until(() => proving.Status != UniTaskStatus.Pending);
            Assert.That(flights.Stopped, Is.EqualTo(1), "its flight was stopped");
            Assert.That(proving.Status, Is.EqualTo(UniTaskStatus.Succeeded), "the run ended with its work, not by cancellation");
            Assert.That(flights.Flown.Count, Is.EqualTo(built + 1), "and no other proof of the draft was flown");
            Assert.That(rig.State.Proofs.Any(p => p.Sheet.SameAs(draft)), Is.False);
            Assert.That(rig.ProofQueue.Pending(rig.State), Is.Empty);
            service.Dispose();
        }

        /// <summary>Gate-4 A-S3: what a run took into the company is saved — once a run, not once a proof, and not when it took nothing.</summary>
        [UnityTest]
        public IEnumerator A_run_that_accepted_proofs_asks_for_one_save()
        {
            var saves = new Saves();
            (CompanyRig rig, _, ProofService service, _) = Service(saves);
            int awaited = rig.ProofQueue.Pending(rig.State).Count;
            Assert.That(awaited, Is.GreaterThan(1), "several proofs: one save for all of them");
            UniTask run = service.ProvePending(CancellationToken.None);
            yield return Until(() => run.Status != UniTaskStatus.Pending);
            Assert.That(rig.ProofQueue.Pending(rig.State), Is.Empty);
            Assert.That(saves.Requests, Is.EqualTo(1));

            run = service.ProvePending(CancellationToken.None);
            yield return Until(() => run.Status != UniTaskStatus.Pending);
            Assert.That(saves.Requests, Is.EqualTo(1), "nothing was awaited: nothing to save");

            // Asked after the scope went (gate-4 A-N5): a cancellation, not an ObjectDisposedException.
            service.Dispose();
            UniTask late = service.ProvePending(CancellationToken.None);
            Assert.That(late.Status, Is.EqualTo(UniTaskStatus.Canceled));
        }

        [UnityTest]
        public IEnumerator The_scope_going_cancels_the_run_and_nothing_is_accepted_after()
        {
            (CompanyRig rig, ScriptedFlights flights, ProofService service, _) = Service();
            flights.Holds = true;
            UniTask run = service.ProvePending(CancellationToken.None);
            yield return null;
            int awaited = rig.ProofQueue.Pending(rig.State).Count;

            service.Dispose();
            yield return Until(() => run.Status != UniTaskStatus.Pending);
            Assert.That(run.Status, Is.EqualTo(UniTaskStatus.Canceled));
            Assert.That(rig.ProofQueue.Pending(rig.State).Count, Is.EqualTo(awaited));
        }

        [UnityTest]
        public IEnumerator Prove_returns_a_refusal_and_proves_a_sheet_already_asked_for()
        {
            (CompanyRig rig, _, ProofService service, _) = Service();
            DesignSheet sheet = rig.State.Design("d1").Sheet;

            UniTask<IReadOnlyList<string>> refused = service.Prove("no-such-design", sheet, CancellationToken.None);
            yield return Until(() => refused.Status != UniTaskStatus.Pending);
            Assert.That(refused.GetAwaiter().GetResult(), Is.Not.Empty, "the refusal is the answer (gate-4 S4)");
            Assert.That(rig.ProofQueue.Pending(rig.State), Is.Not.Empty, "and nothing was flown for it");

            // The starting rocket's proofs were asked for when the year opened: asking again is no refusal, and they are proven.
            UniTask<IReadOnlyList<string>> asked = service.Prove("d1", sheet, CancellationToken.None);
            yield return Until(() => asked.Status != UniTaskStatus.Pending);
            Assert.That(asked.GetAwaiter().GetResult(), Is.Empty);
            Assert.That(rig.ProofQueue.Pending(rig.State), Is.Empty);
            service.Dispose();
        }
    }
}

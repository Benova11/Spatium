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
                        await _gate.Task;
                    }
                }

                return _rig.ProofSource.Prove(ticket.Sheet, ticket.DestinationId, ticket.Fingerprint);
            }
        }

        static (CompanyRig rig, ScriptedFlights flights, ProofService service, Log log) Service()
        {
            CompanyRig rig = CompanyRig.Real();
            rig.ProvesAtOnce = false;
            rig.Start("proofs");
            var flights = new ScriptedFlights(rig);
            var log = new Log();
            return (rig, flights, new ProofService(rig.Session, rig.Source, rig.ProofQueue, flights, log), log);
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

        [UnityTest]
        public IEnumerator A_caller_that_joined_a_run_ends_as_the_run_does_when_it_is_cancelled()
        {
            (CompanyRig rig, ScriptedFlights flights, ProofService service, _) = Service();
            flights.Holds = true;
            var first = new CancellationTokenSource();
            UniTask started = service.ProvePending(first.Token), joined = service.ProvePending(CancellationToken.None);
            yield return null;
            Assert.That(joined.Status, Is.EqualTo(UniTaskStatus.Pending));

            first.Cancel();
            yield return Until(() => started.Status != UniTaskStatus.Pending && joined.Status != UniTaskStatus.Pending);
            Assert.That(started.Status, Is.EqualTo(UniTaskStatus.Canceled));
            Assert.That(joined.Status, Is.EqualTo(UniTaskStatus.Canceled), "not told the proofs are in");
            Assert.That(rig.ProofQueue.Pending(rig.State), Is.Not.Empty, "the records stay provisional");
            Assert.That(service.Current.Running, Is.False);

            // The next call starts a new run and finishes the work.
            flights.Holds = false;
            UniTask again = service.ProvePending(CancellationToken.None);
            yield return Until(() => again.Status != UniTaskStatus.Pending);
            Assert.That(rig.ProofQueue.Pending(rig.State), Is.Empty);
            service.Dispose();
            first.Dispose();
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

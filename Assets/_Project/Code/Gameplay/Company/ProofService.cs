using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Company.Commands;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Company.Flight;
using Spatium.Gameplay.Company.Proving;
using Spatium.Services.Diagnostics;

namespace Spatium.Gameplay.Company
{
    /// <summary>
    /// Gets the company's proofs made (S8 T1): the instant estimate is in the records the moment a proof is asked for (the company's own
    /// rule); this flies each awaited proof off the main thread and takes the result into the company by an <c>AcceptProof</c> command,
    /// on the main thread. The company never flies anything, and the command log replays without this service.
    /// </summary>
    public interface IProofService
    {
        /// <summary>
        /// Proves everything the company awaits — call it after a new game, a load, an undo, and any command that commits a sheet. Designs
        /// whose records are stale are asked for again first. Completes when nothing is awaited that can be proven; while a run is under
        /// way a second call joins it and ends as the run does (done, cancelled or failed). Cancelled — by the caller that started the
        /// run, or with the service's scope — the unfinished records stay provisional (the estimate) and the next call takes them up.
        /// </summary>
        UniTask ProvePending(CancellationToken cancellation);

        /// <summary>
        /// The desk's Prove: asks for the proofs of a sheet drawn from a design (nothing is built) and proves them. Returns why the
        /// request was refused, in plain words; empty when the proofs are in (asked for now, or already asked for).
        /// </summary>
        UniTask<IReadOnlyList<string>> Prove(string designId, DesignSheet sheet, CancellationToken cancellation);
    }

    /// <summary>The proof under way, for the Design desk's rehearsal stream (continuous data: read it, each frame if need be). <see cref="ProofActivity.Idle"/> when none.</summary>
    public interface IProofActivityReader
    {
        ProofActivity Current { get; }

        /// <summary>
        /// The rehearsals of the newest proof flown — the one under way, or the last that finished — copied into <paramref name="into"/> in
        /// the order they landed (a frame can see several land; none is lost between two reads). Returns the newest snapshot of that proof:
        /// which record it is, and where it stood; <see cref="ProofActivity.Idle"/> when none has flown yet.
        /// </summary>
        ProofActivity Rehearsals(List<ProofRehearsal> into);
    }

    public sealed class ProofService : IProofService, IProofActivityReader, IDisposable
    {
        readonly ICompanySession _session;
        readonly ICompanyStateSource _source;
        readonly IProofQueue _queue;
        readonly IProofFlights _flights;
        readonly ILogService _log;
        readonly Latest _latest = new Latest();
        readonly CancellationTokenSource _life = new CancellationTokenSource();
        UniTaskCompletionSource _run;
        int _joined;

        public ProofService(ICompanySession session, ICompanyStateSource source, IProofQueue queue, IProofFlights flights, ILogService log)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _queue = queue ?? throw new ArgumentNullException(nameof(queue));
            _flights = flights ?? throw new ArgumentNullException(nameof(flights));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public ProofActivity Current => _latest.Value;

        public ProofActivity Rehearsals(List<ProofRehearsal> into) => _latest.CopyRehearsals(into);

        /// <summary>The scope is going: the run under way is cancelled (its flights stop at their next step) and nothing is accepted after.</summary>
        public void Dispose()
        {
            if (!_life.IsCancellationRequested)
            {
                _life.Cancel();
            }

            _life.Dispose();
        }

        public async UniTask<IReadOnlyList<string>> Prove(string designId, DesignSheet sheet, CancellationToken cancellation)
        {
            CommandResult asked = _session.Apply(new RequestProof(designId, sheet));
            // Gate-4 S4: a refusal is the answer ("No rocket.", "The sheet is incomplete.") — unless it only says the records are already
            // there, which is no refusal of the player's: what is still awaited of them is proven below.
            if (!asked.Accepted && !(asked.Reasons.Count == 1 && asked.Reasons[0] == ProofDesk.AlreadyAskedFor))
            {
                return asked.Reasons;
            }

            await ProvePending(cancellation);
            return Array.Empty<string>();
        }

        public async UniTask ProvePending(CancellationToken cancellation)
        {
            if (_run != null)
            {
                // Joins the run and ends as it does: done, cancelled or failed (gate-4 S3) — or stops waiting when its own token says so.
                _joined++;
                await _run.Task.AttachExternalCancellation(cancellation);
                return;
            }

            var run = new UniTaskCompletionSource();
            _run = run;
            _joined = 0;
            using (CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellation, _life.Token))
            {
                try
                {
                    await Run(linked.Token);
                    End(run);
                    run.TrySetResult();
                }
                catch (OperationCanceledException cancelled)
                {
                    if (End(run))
                    {
                        run.TrySetCanceled(cancelled.CancellationToken);
                    }

                    throw;
                }
                catch (Exception failure)
                {
                    if (End(run))
                    {
                        run.TrySetException(failure);
                    }

                    throw;
                }
            }
        }

        /// <summary>The run is over before its waiters hear of it: one of them calling again starts a new run.</summary>
        /// <returns>True when callers joined it (they are told how it ended; with none, an outcome nobody awaits is not raised).</returns>
        bool End(UniTaskCompletionSource run)
        {
            _latest.Value = ProofActivity.Idle;
            if (ReferenceEquals(_run, run))
            {
                _run = null;
            }

            return _joined > 0;
        }

        async UniTask Run(CancellationToken cancellation)
        {
            foreach (string designId in _queue.DesignsToRequest(_source.Current))
            {
                _session.Apply(new RequestProof(designId, _source.Current.Design(designId).Sheet));
            }

            // One proof at a time (each uses every core), until nothing is awaited. The queue is read again after each: a sheet committed
            // meanwhile joins it, a superseded draft leaves it, and one dropped and asked again is proven again (it is awaited again).
            // Only a ticket that failed in this run — its flight threw, or the company refused its report and still awaits it — is left
            // for the next run, so neither can loop.
            var failed = new HashSet<string>();
            while (true)
            {
                cancellation.ThrowIfCancellationRequested();
                ProofTicket next = null;
                foreach (ProofTicket ticket in _queue.Pending(_source.Current))
                {
                    if (!failed.Contains(Key(ticket)))
                    {
                        next = ticket;
                        break;
                    }
                }

                if (next == null)
                {
                    return;
                }

                ProofReport report;
                try
                {
                    // The whole proof off the main thread, its preparation included (drawing the vehicle and searching the estimate's payload
                    // before the first flight cost a frame of a quarter of a second when they ran here: S8 T3's capture).
                    ProofTicket ticket = next;
                    report = await UniTask.RunOnThreadPool(() => _flights.Prove(ticket, cancellation, _latest).AsUniTask(false), cancellationToken: cancellation);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    // One proof that cannot be flown does not end the others' (gate-4 S3): its record stays the estimate.
                    _log.Exception(nameof(ProofService), exception);
                    failed.Add(Key(next));
                    await UniTask.SwitchToMainThread(cancellation);
                    continue;
                }

                await UniTask.SwitchToMainThread(cancellation);
                cancellation.ThrowIfCancellationRequested();
                _latest.Value = ProofActivity.Idle;
                CommandResult accepted = _session.Apply(new AcceptProof(report));
                if (!accepted.Accepted)
                {
                    // Dropped or answered while it flew: nothing to do unless it is somehow still awaited.
                    failed.Add(Key(next));
                }
            }
        }

        static string Key(ProofTicket ticket) => ticket.DestinationId + "|" + ticket.Fingerprint;

        /// <summary>The newest activity, written from worker threads and read on the main thread (a reference swap).</summary>
        sealed class Latest : IProgress<ProofActivity>
        {
            volatile ProofActivity _value = ProofActivity.Idle;

            public ProofActivity Value
            {
                get => _value;
                set => _value = value;
            }

            // The rehearsals of the newest proof, kept as they land (worker threads) for the desk's list (the main thread).
            readonly List<ProofRehearsal> _rehearsals = new List<ProofRehearsal>();
            ProofActivity _logged = ProofActivity.Idle;

            public void Report(ProofActivity value)
            {
                lock (_rehearsals)
                {
                    if (value.Fingerprint != _logged.Fingerprint || value.DestinationId != _logged.DestinationId)
                    {
                        _rehearsals.Clear();
                    }

                    if (value.Last != null && (_rehearsals.Count == 0 || _rehearsals[_rehearsals.Count - 1].Index != value.Last.Index))
                    {
                        _rehearsals.Add(value.Last);
                    }

                    _logged = value;
                }

                _value = value;
            }

            public ProofActivity CopyRehearsals(List<ProofRehearsal> into)
            {
                lock (_rehearsals)
                {
                    into.Clear();
                    into.AddRange(_rehearsals);
                    return _logged;
                }
            }
        }
    }
}

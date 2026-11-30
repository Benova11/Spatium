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
using Spatium.Gameplay.Company.Session;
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
        /// way a second call joins it and ends as the run does (done, cancelled or failed). The run is the service's own (gate-4 A-S1):
        /// it ends with the work or with the service's scope, never with a caller — <paramref name="cancellation"/> only ends that
        /// caller's wait. With the scope gone the unfinished records stay provisional (the estimate) and the next year's service takes
        /// them up; one proof is stopped by <see cref="Withdraw"/>.
        /// </summary>
        UniTask ProvePending(CancellationToken cancellation);

        /// <summary>
        /// The desk's Prove: asks for the proofs of a sheet drawn from a design (nothing is built) and proves them. Returns why the
        /// request was refused, in plain words; empty when the proofs are in (asked for now, or already asked for).
        /// </summary>
        UniTask<IReadOnlyList<string>> Prove(string designId, DesignSheet sheet, CancellationToken cancellation);

        /// <summary>
        /// The desk's Cancel: the request for a draft's proofs is taken back by command (its records still awaited are dropped, so nobody
        /// flies them later) and, when one of them is the flight under way, that flight is stopped at its next step. Every other proof
        /// flies on. Returns why nothing was taken back; empty when it was.
        /// </summary>
        IReadOnlyList<string> Withdraw(string designId, DesignSheet sheet);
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
        readonly ICompanyAutosave _autosave;
        readonly ILogService _log;
        readonly Latest _latest = new Latest();
        readonly CancellationTokenSource _life = new CancellationTokenSource();
        readonly CancellationToken _lifeToken;
        UniTaskCompletionSource _run;
        // The flight under way and its own stop (main thread only): Withdraw ends this one flight, the scope every one.
        ProofTicket _flying;
        CancellationTokenSource _flight;
        bool _changed, _disposed;

        public ProofService(ICompanySession session, ICompanyStateSource source, IProofQueue queue, IProofFlights flights, ICompanyAutosave autosave, ILogService log)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _queue = queue ?? throw new ArgumentNullException(nameof(queue));
            _flights = flights ?? throw new ArgumentNullException(nameof(flights));
            _autosave = autosave ?? throw new ArgumentNullException(nameof(autosave));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _lifeToken = _life.Token;
        }

        public ProofActivity Current => _latest.Value;

        public ProofActivity Rehearsals(List<ProofRehearsal> into) => _latest.CopyRehearsals(into);

        /// <summary>The scope is going: the run under way is cancelled (its flights stop at their next step) and nothing is accepted after.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _life.Cancel();
            _life.Dispose();
        }

        public async UniTask<IReadOnlyList<string>> Prove(string designId, DesignSheet sheet, CancellationToken cancellation)
        {
            // Records already there are no refusal of the player's (gate-4 S4): what is still awaited of them is proven below.
            if (!_queue.Asked(_source.Current, designId, sheet))
            {
                CommandResult asked = _session.Apply(new RequestProof(designId, sheet));
                if (!asked.Accepted)
                {
                    return asked.Reasons;
                }

                _autosave.Request();
            }

            await ProvePending(cancellation);
            return Array.Empty<string>();
        }

        public IReadOnlyList<string> Withdraw(string designId, DesignSheet sheet)
        {
            CommandResult withdrawn = _session.Apply(new WithdrawProof(designId, sheet));
            if (!withdrawn.Accepted)
            {
                return withdrawn.Reasons;
            }

            _autosave.Request();
            ProofTicket flying = _flying;
            if (flying != null && !_flight.IsCancellationRequested)
            {
                // The flight under way is stopped when its record went with the request; any other flies on.
                DesignProof record = _source.Current.Proof(flying.Fingerprint, flying.DestinationId);
                if (record == null || record.Status != ProofStatus.Provisional)
                {
                    _flight.Cancel();
                }
            }

            return Array.Empty<string>();
        }

        public UniTask ProvePending(CancellationToken cancellation)
        {
            if (_disposed)
            {
                // Asked after the scope went (a request already on its way): nothing flies, and the caller hears it as a cancellation.
                return UniTask.FromCanceled(_lifeToken);
            }

            UniTaskCompletionSource run = _run;
            if (run == null)
            {
                run = _run = new UniTaskCompletionSource();
                RunToEnd(run).Forget();
            }

            // Every caller waits on the one run; a caller's token ends its wait and nothing else.
            return run.Task.AttachExternalCancellation(cancellation);
        }

        async UniTaskVoid RunToEnd(UniTaskCompletionSource run)
        {
            try
            {
                await Run();
                End(run);
                run.TrySetResult();
            }
            catch (OperationCanceledException cancelled)
            {
                // A flight stopped with the scope ends on its worker thread: the run's own state is the main thread's.
                await UniTask.SwitchToMainThread();
                End(run);
                run.TrySetCanceled(cancelled.CancellationToken);
            }
            catch (Exception failure)
            {
                await UniTask.SwitchToMainThread();
                End(run);
                run.TrySetException(failure);
            }
        }

        /// <summary>
        /// The run is over before its waiters hear of it: one of them calling again starts a new run. What it took into the company is
        /// saved — once a run, not once a proof (gate-4 A-S3) — unless the scope is going (leaving the company saves the year itself).
        /// </summary>
        void End(UniTaskCompletionSource run)
        {
            _latest.Value = ProofActivity.Idle;
            if (ReferenceEquals(_run, run))
            {
                _run = null;
            }

            if (_changed && !_disposed)
            {
                _autosave.Request();
            }

            _changed = false;
        }

        async UniTask Run()
        {
            foreach (string designId in _queue.DesignsToRequest(_source.Current))
            {
                _changed |= _session.Apply(new RenewProofs(designId)).Accepted;
            }

            // One proof at a time (each uses every core), until nothing is awaited. The queue is read again after each: a sheet committed
            // meanwhile joins it, a superseded draft leaves it, and one dropped and asked again is proven again (it is awaited again).
            // Only a ticket that failed in this run — its flight threw, or the company refused its report and still awaits it — is left
            // for the next run, so neither can loop.
            var failed = new HashSet<string>();
            while (true)
            {
                _lifeToken.ThrowIfCancellationRequested();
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

                ProofReport report = null;
                Exception failure = null;
                ProofTicket flying = next;
                var stop = CancellationTokenSource.CreateLinkedTokenSource(_lifeToken);
                CancellationToken flight = stop.Token;
                _flying = flying;
                _flight = stop;
                try
                {
                    // The whole proof off the main thread, its preparation included (drawing the vehicle and searching the estimate's payload
                    // before the first flight cost a frame of a quarter of a second when they ran here: S8 T3's capture).
                    report = await UniTask.RunOnThreadPool(() => _flights.Prove(flying, flight, _latest).AsUniTask(false), cancellationToken: flight);
                }
                catch (OperationCanceledException)
                {
                    if (_lifeToken.IsCancellationRequested)
                    {
                        throw;
                    }

                    // Withdrawn while it flew (gate-4 A-S1): this flight only. Its record went with the request, so the queue no longer has it.
                }
                catch (Exception exception)
                {
                    // One proof that cannot be flown does not end the others' (gate-4 S3): its record stays the estimate.
                    failure = exception;
                }

                // Back on the main thread at its next frame — never inside whatever ended the flight: a Withdraw that stops it runs the
                // flight's continuations inline, in the middle of its own work.
                await UniTask.Yield(PlayerLoopTiming.Update, _lifeToken);
                _lifeToken.ThrowIfCancellationRequested();
                _flying = null;
                _flight = null;
                stop.Dispose();
                _latest.Value = ProofActivity.Idle;
                if (failure != null)
                {
                    _log.Exception(nameof(ProofService), failure);
                }

                if (report == null)
                {
                    // Not flown to its end: left for the next run if it is somehow still awaited.
                    failed.Add(Key(flying));
                    continue;
                }

                if (_session.Apply(new AcceptProof(report)).Accepted)
                {
                    _changed = true;
                }
                else
                {
                    // Dropped or answered while it flew: nothing to do unless it is somehow still awaited.
                    failed.Add(Key(flying));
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

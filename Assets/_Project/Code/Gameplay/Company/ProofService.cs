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
        /// Proves everything the company awaits — call it after a new game, a load, and any command that commits a sheet. Designs whose
        /// records are stale are asked for again first. Completes when nothing is awaited; while a run is under way a second call joins
        /// it. Cancelled, the unfinished records stay provisional (the estimate) and the next call takes them up.
        /// </summary>
        UniTask ProvePending(CancellationToken cancellation);

        /// <summary>
        /// The desk's Prove: asks for the proofs of a sheet drawn from a design (nothing is built) and proves them. Returns why the
        /// request was refused, in plain words; empty when the proofs are in.
        /// </summary>
        UniTask<IReadOnlyList<string>> Prove(string designId, DesignSheet sheet, CancellationToken cancellation);
    }

    /// <summary>The proof under way, for the Design desk's rehearsal stream (continuous data: read it, each frame if need be). <see cref="ProofActivity.Idle"/> when none.</summary>
    public interface IProofActivityReader
    {
        ProofActivity Current { get; }
    }

    public sealed class ProofService : IProofService, IProofActivityReader
    {
        readonly ICompanySession _session;
        readonly ICompanyStateSource _source;
        readonly IProofQueue _queue;
        readonly IProofFlights _flights;
        readonly Latest _latest = new Latest();
        UniTaskCompletionSource _run;

        public ProofService(ICompanySession session, ICompanyStateSource source, IProofQueue queue, IProofFlights flights)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _queue = queue ?? throw new ArgumentNullException(nameof(queue));
            _flights = flights ?? throw new ArgumentNullException(nameof(flights));
        }

        public ProofActivity Current => _latest.Value;

        public async UniTask<IReadOnlyList<string>> Prove(string designId, DesignSheet sheet, CancellationToken cancellation)
        {
            CommandResult asked = _session.Apply(new RequestProof(designId, sheet));
            if (!asked.Accepted && _queue.Pending(_source.Current).Count == 0)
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
                await _run.Task.AttachExternalCancellation(cancellation);
                return;
            }

            var run = new UniTaskCompletionSource();
            _run = run;
            try
            {
                await Run(cancellation);
            }
            finally
            {
                _latest.Value = ProofActivity.Idle;
                _run = null;
                run.TrySetResult();
            }
        }

        async UniTask Run(CancellationToken cancellation)
        {
            foreach (string designId in _queue.DesignsToRequest(_source.Current))
            {
                _session.Apply(new RequestProof(designId, _source.Current.Design(designId).Sheet));
            }

            // One proof at a time (each uses every core). The queue is read again after each: a sheet committed meanwhile joins it, a
            // superseded draft leaves it. A ticket is tried once a run, so a result the company refuses cannot loop.
            var tried = new HashSet<string>();
            while (true)
            {
                ProofTicket next = null;
                foreach (ProofTicket ticket in _queue.Pending(_source.Current))
                {
                    if (!tried.Contains(ticket.Fingerprint))
                    {
                        next = ticket;
                        break;
                    }
                }

                if (next == null)
                {
                    return;
                }

                tried.Add(next.Fingerprint);
                ProofReport report = await _flights.Prove(next, cancellation, _latest).AsUniTask();
                await UniTask.SwitchToMainThread(cancellation);
                _session.Apply(new AcceptProof(report));
            }
        }

        /// <summary>The newest activity, written from worker threads and read on the main thread (a reference swap).</summary>
        sealed class Latest : IProgress<ProofActivity>
        {
            volatile ProofActivity _value = ProofActivity.Idle;

            public ProofActivity Value
            {
                get => _value;
                set => _value = value;
            }

            public void Report(ProofActivity value) => _value = value;
        }
    }
}

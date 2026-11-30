using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Gameplay.Company.Proving;
using Spatium.Gameplay.Company.Session;
using Spatium.Services.Diagnostics;

namespace Spatium.Gameplay.Company.Desk
{
    /// <summary>Where the desk's own Prove stands.</summary>
    public enum DeskProofStatus
    {
        /// <summary>Nothing was asked of this draft.</summary>
        None = 0,

        /// <summary>Its rehearsals are flying (or wait their turn behind another proof).</summary>
        Running = 1,

        /// <summary>Every proof asked for is in: the read models have the result.</summary>
        Done = 2,

        /// <summary>The player stopped it: the draft stays, unproven.</summary>
        Cancelled = 3,

        /// <summary>The company refused the request (<see cref="IDeskProving.Refusals"/> says why).</summary>
        Refused = 4,

        /// <summary>The flight side failed; the log has the cause.</summary>
        Failed = 5,
    }

    /// <summary>One destination's proof as the desk lists it: its rehearsals in the order they landed, and the newest snapshot of it.</summary>
    public sealed class DeskProofLeg
    {
        readonly List<ProofRehearsal> _rehearsals = new List<ProofRehearsal>();

        public DeskProofLeg(string destinationId)
        {
            DestinationId = destinationId;
            Latest = ProofActivity.Idle;
        }

        public string DestinationId { get; }
        public IReadOnlyList<ProofRehearsal> Rehearsals => _rehearsals;
        public ProofActivity Latest { get; private set; }

        /// <returns>True when anything was new.</returns>
        internal bool Take(ProofActivity latest, List<ProofRehearsal> rehearsals)
        {
            bool moved = !ReferenceEquals(latest, Latest) || rehearsals.Count != _rehearsals.Count;
            Latest = latest;
            _rehearsals.Clear();
            _rehearsals.AddRange(rehearsals);
            return moved;
        }
    }

    /// <summary>
    /// The desk's Prove (year-one UX §4.5; S8 T5): asks for a draft's proofs, follows their rehearsals as they land, and can stop them.
    /// Nothing is built. The proofs themselves are the proof service's — flown off the main thread, taken into the company by command —
    /// so the player may leave the desk while they fly: the result is in the company's records either way.
    /// </summary>
    public interface IDeskProving
    {
        DeskProofStatus Status { get; }

        /// <summary>The draft the status speaks of; null with <see cref="DeskProofStatus.None"/>.</summary>
        DesignSheet Sheet { get; }

        string DesignId { get; }

        /// <summary>A leg per destination flown so far, in the order they were flown.</summary>
        IReadOnlyList<DeskProofLeg> Legs { get; }

        IReadOnlyList<string> Refusals { get; }

        /// <summary>Moves when the status did (asked, done, stopped, forgotten): everything the desk shows may have.</summary>
        int Version { get; }

        /// <summary>Moves when a rehearsal landed: only the list of rehearsals did (gate-4 A-S6).</summary>
        int RehearsalVersion { get; }

        void Prove(string designId, DesignSheet sheet);

        /// <summary>
        /// Stops the draft's proof: the request is taken back, so nobody flies it later, and its flight under way ends at its next
        /// step. Proofs of anything else — a block built meanwhile — fly on (<see cref="IProofService.Withdraw"/>).
        /// </summary>
        void Cancel();

        /// <summary>Forgets the last proof's rehearsals (the draft changed); a proof under way is cancelled first.</summary>
        void Clear();

        /// <summary>
        /// Lets go of the proof without stopping it (the draft was built: its proofs are the new block's, and fly on for the Board).
        /// </summary>
        void Release();

        /// <summary>Takes up what landed since the last frame.</summary>
        void Tick();
    }

    public sealed class DeskProving : IDeskProving, IDisposable
    {
        readonly IProofService _proofs;
        readonly IProofActivityReader _activity;
        readonly ICompanyStateSource _source;
        readonly ILogService _log;
        readonly List<DeskProofLeg> _legs = new List<DeskProofLeg>();
        readonly List<ProofRehearsal> _scratch = new List<ProofRehearsal>();
        readonly HashSet<string> _fingerprints = new HashSet<string>(StringComparer.Ordinal);
        CancellationTokenSource _cancel;
        ProofActivity _seen = ProofActivity.Idle;
        int _run;

        public DeskProving(IProofService proofs, IProofActivityReader activity, ICompanyStateSource source, ILogService log)
        {
            _proofs = proofs ?? throw new ArgumentNullException(nameof(proofs));
            _activity = activity ?? throw new ArgumentNullException(nameof(activity));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        public DeskProofStatus Status { get; private set; }
        public DesignSheet Sheet { get; private set; }
        public string DesignId { get; private set; } = string.Empty;
        public IReadOnlyList<DeskProofLeg> Legs => _legs;
        public IReadOnlyList<string> Refusals { get; private set; } = Array.Empty<string>();
        public int Version { get; private set; }
        public int RehearsalVersion { get; private set; }

        public void Prove(string designId, DesignSheet sheet)
        {
            if (Status == DeskProofStatus.Running || sheet == null)
            {
                return;
            }

            Forget();
            DesignId = designId;
            Sheet = sheet.Copy();
            Status = DeskProofStatus.Running;
            Version++;
            _cancel = new CancellationTokenSource();
            Run(++_run, designId, Sheet, _cancel.Token).Forget();
        }

        async UniTaskVoid Run(int run, string designId, DesignSheet sheet, CancellationToken cancellation)
        {
            DeskProofStatus ended;
            IReadOnlyList<string> refusals = Array.Empty<string>();
            try
            {
                // The request is a command, applied before the first await: the records exist by the time the call returns to us.
                UniTask<IReadOnlyList<string>> proving = _proofs.Prove(designId, sheet, cancellation);
                Remember(designId, sheet);
                refusals = await proving;
                ended = refusals.Count > 0 ? DeskProofStatus.Refused : DeskProofStatus.Done;
            }
            catch (OperationCanceledException)
            {
                ended = DeskProofStatus.Cancelled;
            }
            catch (Exception exception)
            {
                _log.Exception(nameof(DeskProving), exception);
                ended = DeskProofStatus.Failed;
            }

            if (run != _run || Status != DeskProofStatus.Running)
            {
                // Cancelled or forgotten meanwhile: that already said how it ended.
                return;
            }

            TakeUp();
            Refusals = refusals;
            Status = ended;
            Version++;
        }

        /// <summary>The records of the draft, by fingerprint: the rehearsals that are this draft's are those of these records.</summary>
        void Remember(string designId, DesignSheet sheet)
        {
            _fingerprints.Clear();
            foreach (DesignProof proof in _source.Current.Proofs)
            {
                if (proof.DesignId == designId && proof.Sheet.SameAs(sheet))
                {
                    _fingerprints.Add(proof.Fingerprint);
                }
            }
        }

        public void Cancel()
        {
            if (Status != DeskProofStatus.Running)
            {
                return;
            }

            Status = DeskProofStatus.Cancelled;
            Version++;
            // The desk's token ends the desk's own wait and nothing else (gate-4 A-S1); the proof service takes the request back by
            // command and stops this draft's flight, not the run.
            _cancel.Cancel();
            _proofs.Withdraw(DesignId, Sheet);
        }

        public void Clear()
        {
            if (Status == DeskProofStatus.None)
            {
                return;
            }

            Cancel();
            Forget();
            Version++;
        }

        public void Release()
        {
            if (Status == DeskProofStatus.None)
            {
                return;
            }

            Forget();
            Version++;
        }

        void Forget()
        {
            // The token is only the desk's wait: a run let go while it flies is waited for no longer, and flies on.
            _run++;
            CancellationTokenSource wait = _cancel;
            _cancel = null;
            if (wait != null)
            {
                wait.Cancel();
                wait.Dispose();
            }

            _legs.Clear();
            _fingerprints.Clear();
            Refusals = Array.Empty<string>();
            Sheet = null;
            DesignId = string.Empty;
            Status = DeskProofStatus.None;
        }

        public void Tick()
        {
            if (Status != DeskProofStatus.Running)
            {
                return;
            }

            ProofActivity current = _activity.Current;
            if (!ReferenceEquals(current, _seen))
            {
                _seen = current;
                TakeUp();
            }
        }

        /// <summary>The newest proof's rehearsals, when that proof is this draft's.</summary>
        void TakeUp()
        {
            ProofActivity newest = _activity.Rehearsals(_scratch);
            if (!newest.Running || !_fingerprints.Contains(newest.Fingerprint))
            {
                return;
            }

            DeskProofLeg leg = null;
            foreach (DeskProofLeg known in _legs)
            {
                if (known.DestinationId == newest.DestinationId)
                {
                    leg = known;
                }
            }

            if (leg == null)
            {
                leg = new DeskProofLeg(newest.DestinationId);
                _legs.Add(leg);
            }

            if (leg.Take(newest, _scratch))
            {
                RehearsalVersion++;
            }
        }

        public void Dispose()
        {
            _cancel?.Dispose();
            _cancel = null;
        }
    }
}

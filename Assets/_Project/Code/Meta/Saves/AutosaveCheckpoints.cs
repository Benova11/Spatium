using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Bodies;
using Spatium.Core.Simulation;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// The game's <see cref="ISimulationCheckpoints"/> since S6 T5 (living-vehicle UX §11.1: saves on disk replace the in-memory checkpoints):
    /// each checkpoint the simulation takes (<see cref="CheckpointPhase"/>: launch, before a burn, touchdown, orbit after ascent, ENTRY PREP)
    /// is an autosave of this flight; the list is this flight's autosaves at those moments (the launch one first, then by simulation time);
    /// a restore loads one (the loader's checks and swap; it completes before it returns — a menu action). An autosave is held in memory only
    /// from its capture until its file is written (a revert in that moment loads the held document) — the one place a snapshot stays in
    /// memory. <see cref="RestoreCount"/> is the restore path's: it moves for loads from the save screen too.
    /// </summary>
    public sealed class AutosaveCheckpoints : ISimulationCheckpoints
    {
        readonly IAutosaveTaker _taker;
        readonly IFlightLoadNow _loader;
        readonly ISaveCatalogue _catalogue;
        readonly IFlightIdentity _flight;
        readonly ISimulationRestore _restore;
        readonly List<HeldAutosave> _listed = new List<HeldAutosave>();
        readonly List<Checkpoint> _checkpoints = new List<Checkpoint>();
        int _listedRevision = -1, _listedHeldVersion = -1;
        string _listedFlight;

        public AutosaveCheckpoints(IAutosaveTaker taker, IFlightLoadNow loader, ISaveCatalogue catalogue, IFlightIdentity flight, ISimulationRestore restore)
        {
            _taker = taker;
            _loader = loader;
            _catalogue = catalogue;
            _flight = flight;
            _restore = restore;
        }

        public IReadOnlyList<Checkpoint> Checkpoints
        {
            get
            {
                Relist();
                return _checkpoints;
            }
        }

        public int RestoreCount => _restore.RestoreCount;

        public void Take(CheckpointKind kind, BodyId body, int index) => _taker.Take(kind, body, index);

        public bool Restore(int position)
        {
            Relist();
            if (position < 0 || position >= _listed.Count)
            {
                return false;
            }

            HeldAutosave item = _listed[position];
            FlightLoadResult result = item.Document != null ? _loader.Load(item.Entry, item.Document) : _loader.Load(item.Slot, ContentPolicy.AcceptChanged);
            return result.Succeeded;
        }

        public bool RestoreLaunch()
        {
            Relist();
            return _listed.Count > 0 && _listed[0].Checkpoint.Kind == CheckpointKind.Launch && Restore(0);
        }

        /// <summary>Rebuilds the list when the catalogue, the held autosaves or the flight changed.</summary>
        void Relist()
        {
            if (_listedRevision == _catalogue.Revision && _listedHeldVersion == _taker.Version && _listedFlight == _flight.FlightId)
            {
                return;
            }

            _listedRevision = _catalogue.Revision;
            _listedHeldVersion = _taker.Version;
            _listedFlight = _flight.FlightId;
            _listed.Clear();
            var slots = new HashSet<string>();
            foreach (HeldAutosave held in _taker.Held)
            {
                if (held.Entry.FlightId == _flight.FlightId)
                {
                    _listed.Add(held);
                    slots.Add(held.Slot);
                }
            }

            foreach (SaveEntry entry in _catalogue.Entries)
            {
                if (entry.FlightId == _flight.FlightId && entry.Kind == SaveSlotKind.Auto && entry.Loadable
                    && AutosaveMoments.TryKindOf(entry.Moment, out CheckpointKind kind) && !slots.Contains(entry.SlotId))
                {
                    var checkpoint = new Checkpoint(kind, entry.Summary.SimulationTime, entry.Body, AutosaveMoments.IndexOf(entry.Name));
                    _listed.Add(new HeldAutosave(entry.SlotId, checkpoint, entry, null));
                }
            }

            // The launch one first, then the others by simulation time (oldest first), as the in-memory list was.
            _listed.Sort((a, b) =>
            {
                bool la = a.Checkpoint.Kind == CheckpointKind.Launch, lb = b.Checkpoint.Kind == CheckpointKind.Launch;
                return la != lb ? (la ? -1 : 1) : a.Checkpoint.Time.CompareTo(b.Checkpoint.Time);
            });
            _checkpoints.Clear();
            foreach (HeldAutosave held in _listed)
            {
                _checkpoints.Add(held.Checkpoint);
            }
        }
    }

    /// <summary>A checkpoint autosave: its slot, the checkpoint it stands for, its list entry, and its document while the write is under way.</summary>
    public sealed class HeldAutosave
    {
        public HeldAutosave(string slot, Checkpoint checkpoint, SaveEntry entry, FlightSaveDocument document)
        {
            Slot = slot;
            Checkpoint = checkpoint;
            Entry = entry;
            Document = document;
        }

        public string Slot { get; }
        public Checkpoint Checkpoint { get; }
        public SaveEntry Entry { get; }

        /// <summary>The captured document while its write is under way; null once on disk.</summary>
        public FlightSaveDocument Document { get; }
    }

    /// <summary>The checkpoint autosaves' taker, with what it holds in memory until written.</summary>
    public interface IAutosaveTaker : ICheckpointTaker
    {
        /// <summary>The autosaves captured and not yet written.</summary>
        IReadOnlyList<HeldAutosave> Held { get; }

        /// <summary>Moves whenever <see cref="Held"/> changes.</summary>
        int Version { get; }
    }

    /// <summary>
    /// Takes the checkpoint autosaves (the checkpoint phase's <see cref="ICheckpointTaker"/>; S6 T5): inside the step, the capture (no
    /// coordinator carry), then the write off the main thread; the document is held until its file exists. Depends on nothing of the restore
    /// side, so the step's phases never depend on the loader.
    /// </summary>
    public sealed class AutosaveTaker : IAutosaveTaker
    {
        readonly IFlightSnapshots _snapshots;
        readonly IFlightSaveWriter _writer;
        readonly List<HeldAutosave> _held = new List<HeldAutosave>();

        public AutosaveTaker(IFlightSnapshots snapshots, IFlightSaveWriter writer)
        {
            _snapshots = snapshots;
            _writer = writer;
        }

        /// <summary>The autosaves captured and not yet written.</summary>
        public IReadOnlyList<HeldAutosave> Held => _held;

        /// <summary>Moves whenever <see cref="Held"/> changes.</summary>
        public int Version { get; private set; }

        public void Take(CheckpointKind kind, BodyId body, int index)
        {
            AutosaveMoment moment = AutosaveMoments.MomentOf(kind);
            FlightSaveDocument document = _snapshots.Capture(SaveSlotKind.Auto, AutosaveMoments.Name(moment, index), moment, CoordinatorCarry.None);
            string slot = _writer.SlotFor(document.Header);
            var held = new HeldAutosave(slot, new Checkpoint(kind, SimulationCheckpoints.Time(document.Roots), body, index),
                new SaveEntry(slot, document.Header, document.Summary, SaveCompatibility.Identical), document);
            _held.Add(held);
            Version++;
            Write(held).Forget();
        }

        async UniTaskVoid Write(HeldAutosave held)
        {
            try
            {
                await _writer.WriteAsync(held.Slot, held.Document, CancellationToken.None);
            }
            finally
            {
                // Written (or refused: then nothing is left to revert to, as a failed write leaves no file).
                _held.Remove(held);
                Version++;
            }
        }
    }
}

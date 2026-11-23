using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Simulation;

namespace Spatium.Meta.Saves
{
    /// <summary>Writes a captured save document to its slot (the saver's back half, shared with the checkpoint autosaves).</summary>
    public interface IFlightSaveWriter
    {
        /// <summary>The slot a document will be written to (decided on the main thread, before the write).</summary>
        string SlotFor(SaveHeader header);

        /// <summary>Encodes and writes <paramref name="document"/> to <paramref name="slotId"/> off the main thread, then lists it and drops what its ring no longer keeps.</summary>
        UniTask<FlightSaveResult> WriteAsync(string slotId, FlightSaveDocument document, CancellationToken cancellationToken);
    }

    /// <summary>
    /// The writer's own account of its writes (the HUD's <c>SAVING</c> / <c>SAVED</c> indicator and the periodic autosave's count, living-vehicle
    /// UX §11.2; S6 T6b): what is being written now and what last landed on disk — never inferred from the catalogue, which also changes on a
    /// delete or a refresh. Main thread.
    /// </summary>
    public interface ISaveActivity
    {
        /// <summary>Saves asked for and not yet on disk (queued or writing).</summary>
        int Writing { get; }

        /// <summary>Saves written to disk since start-up (any kind, the checkpoint autosaves included): it changes only when a write completes.</summary>
        int Written { get; }

        /// <summary>The save the last completed write put on disk, as listed; null before the first.</summary>
        SaveEntry LastWritten { get; }
    }

    /// <inheritdoc cref="IFlightSaveWriter"/>
    /// <remarks>
    /// Thread pool: encoding and the atomic write. Main thread: the slot choice and the catalogue update. Writes are serialised (one at a time,
    /// in call order), so a quicksave pressed during an autosave's write waits for it and files never interleave.
    /// </remarks>
    public sealed class SaveWriter : IFlightSaveWriter, ISaveActivity
    {
        readonly IFlightSaveCodec _codec;
        readonly ISaveStorage _storage;
        readonly ISaveCatalogueIndex _catalogue;
        readonly SaveSlotPolicy _policy;
        readonly SemaphoreSlim _writing = new SemaphoreSlim(1, 1);
        readonly HashSet<string> _pendingIds = new HashSet<string>();

        public SaveWriter(IFlightSaveCodec codec, ISaveStorage storage, ISaveCatalogueIndex catalogue, SaveSlotPolicy policy)
        {
            _codec = codec;
            _storage = storage;
            _catalogue = catalogue;
            _policy = policy;
        }

        public string SlotFor(SaveHeader header)
        {
            var taken = new HashSet<string>(_pendingIds);
            foreach (SaveEntry entry in _catalogue.Entries)
            {
                taken.Add(entry.SlotId);
            }

            string id = _policy.NewSlotId(header.Kind, header.FlightId, header.Name, header.SavedUtc, taken);
            _pendingIds.Add(id);
            return id;
        }

        public int Writing { get; private set; }

        public int Written { get; private set; }

        public SaveEntry LastWritten { get; private set; }

        public async UniTask<FlightSaveResult> WriteAsync(string slotId, FlightSaveDocument document, CancellationToken cancellationToken)
        {
            Writing++;
            try
            {
                return await WriteInTurnAsync(slotId, document, cancellationToken);
            }
            finally
            {
                Writing--;
            }
        }

        async UniTask<FlightSaveResult> WriteInTurnAsync(string slotId, FlightSaveDocument document, CancellationToken cancellationToken)
        {
            await _writing.WaitAsync(cancellationToken);
            try
            {
                EncodedSave encoded;
                try
                {
                    encoded = await UniTask.RunOnThreadPool(() => _codec.Encode(document), cancellationToken: cancellationToken);
                }
                catch (SaveFormatException)
                {
                    return FlightSaveResult.Refused(SaveRefusal.Unwritable);
                }

                if (!await _storage.WriteAsync(slotId, encoded.Text, cancellationToken))
                {
                    return FlightSaveResult.Refused(SaveRefusal.StorageFailed);
                }

                var entry = new SaveEntry(slotId, encoded.Header, document.Summary, SaveCompatibility.Identical);
                _catalogue.Put(entry);
                LastWritten = entry;
                Written++;
                foreach (string expired in _policy.Expired(entry, _catalogue.Entries))
                {
                    if (await _storage.DeleteAsync(expired, cancellationToken))
                    {
                        _catalogue.Remove(expired);
                    }
                }

                return FlightSaveResult.Saved(entry);
            }
            finally
            {
                _pendingIds.Remove(slotId);
                _writing.Release();
            }
        }
    }

    /// <inheritdoc cref="IFlightSaver"/>
    /// <remarks>
    /// The capture is the only main-thread work of any size: the copier's snapshot, measured 0.5–1.6 ms mid-mission (≤ 6 ms on the pad's
    /// first, cold capture) for the LV-9 lunar stack on an M-series Mac under .NET 6; encoding (7–17 ms) and the write run on the thread pool.
    /// </remarks>
    public sealed class FlightSaver : IFlightSaver
    {
        readonly IFlightSnapshots _snapshots;
        readonly IFlightSaveWriter _writer;
        readonly ISimulationCoordinatorCarry _coordinator;
        readonly SaveSlotPolicy _policy;

        public FlightSaver(IFlightSnapshots snapshots, IFlightSaveWriter writer, ISimulationCoordinatorCarry coordinator, SaveSlotPolicy policy)
        {
            _snapshots = snapshots;
            _writer = writer;
            _coordinator = coordinator;
            _policy = policy;
        }

        public SaveRefusal CanSave => _snapshots.Refusal;

        public UniTask<FlightSaveResult> QuicksaveAsync(CancellationToken cancellationToken) =>
            Save(SaveSlotKind.Quick, "quicksave", AutosaveMoment.None, cancellationToken);

        public UniTask<FlightSaveResult> SaveNamedAsync(string name, CancellationToken cancellationToken) =>
            _policy.IsValidName(name) ? Save(SaveSlotKind.Named, name.Trim(), AutosaveMoment.None, cancellationToken)
                : UniTask.FromResult(FlightSaveResult.Refused(SaveRefusal.InvalidName));

        public UniTask<FlightSaveResult> AutosaveAsync(AutosaveMoment moment, CancellationToken cancellationToken) =>
            Save(SaveSlotKind.Auto, moment.ToString(), moment, cancellationToken);

        UniTask<FlightSaveResult> Save(SaveSlotKind kind, string name, AutosaveMoment moment, CancellationToken cancellationToken)
        {
            SaveRefusal refusal = _snapshots.Refusal;
            if (refusal != SaveRefusal.None)
            {
                return UniTask.FromResult(FlightSaveResult.Refused(refusal));
            }

            // Between frames: the coordinator's carry travels, so the same frames after a load take the same steps.
            FlightSaveDocument document = _snapshots.Capture(kind, name, moment, _coordinator.Carry);
            return _writer.WriteAsync(_writer.SlotFor(document.Header), document, cancellationToken);
        }
    }
}

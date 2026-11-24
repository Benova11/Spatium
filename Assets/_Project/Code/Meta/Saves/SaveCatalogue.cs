using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Services.Runtime;

namespace Spatium.Meta.Saves
{
    /// <summary>The saver's side of the catalogue (ISP: the screens only read it): a save written or removed changes the list at once.</summary>
    public interface ISaveCatalogueIndex
    {
        IReadOnlyList<SaveEntry> Entries { get; }

        /// <summary>The entry for a save just written (replacing one with its id).</summary>
        void Put(SaveEntry entry);

        /// <summary>Forgets a save removed from disk.</summary>
        void Remove(string slotId);

        /// <summary>The list entry a save's head describes, compatibility judged against this build.</summary>
        SaveEntry EntryOf(string slotId, SaveDecodeResult head);
    }

    /// <inheritdoc cref="ISaveCatalogue"/>
    public sealed class SaveCatalogue : ISaveCatalogue, ISaveCatalogueIndex
    {
        readonly ISaveStorage _storage;
        readonly IFlightSaveCodec _codec;
        readonly IBuildIdentity _build;
        readonly List<SaveEntry> _entries = new List<SaveEntry>();

        public SaveCatalogue(ISaveStorage storage, IFlightSaveCodec codec, IBuildIdentity build)
        {
            _storage = storage;
            _codec = codec;
            _build = build;
        }

        public IReadOnlyList<SaveEntry> Entries => _entries;

        public int Revision { get; private set; }

        public async UniTask RefreshAsync(CancellationToken cancellationToken)
        {
            IReadOnlyList<KeyValuePair<string, string>> files = await _storage.ReadAllAsync(cancellationToken);
            // Header reads are cheap (the reader stops before the state) but the texts are large: parse them off the main thread too.
            List<SaveEntry> read = await UniTask.RunOnThreadPool(() => Heads(files), cancellationToken: cancellationToken);
            _entries.Clear();
            _entries.AddRange(read);
            Sort();
        }

        public async UniTask<bool> DeleteAsync(string slotId, CancellationToken cancellationToken)
        {
            bool deleted = await _storage.DeleteAsync(slotId, cancellationToken);
            Remove(slotId);
            return deleted;
        }

        public bool TryGetNewest(string flightId, out SaveEntry entry)
        {
            foreach (SaveEntry candidate in _entries)
            {
                if (candidate.FlightId == flightId && candidate.Kind != SaveSlotKind.Named && candidate.Loadable)
                {
                    entry = candidate;
                    return true;
                }
            }

            entry = null;
            return false;
        }

        public bool TryGetNewestLoadable(string flightId, out SaveEntry entry)
        {
            // Entries are newest first.
            foreach (SaveEntry candidate in _entries)
            {
                if (candidate.FlightId == flightId && candidate.Loadable)
                {
                    entry = candidate;
                    return true;
                }
            }

            entry = null;
            return false;
        }

        public bool TryGetNamed(string name, out SaveEntry entry)
        {
            foreach (SaveEntry candidate in _entries)
            {
                if (candidate.Kind == SaveSlotKind.Named && string.Equals(candidate.Name, name?.Trim(), StringComparison.Ordinal))
                {
                    entry = candidate;
                    return true;
                }
            }

            entry = null;
            return false;
        }

        public void Put(SaveEntry entry)
        {
            _entries.RemoveAll(e => e.SlotId == entry.SlotId);
            _entries.Add(entry);
            Sort();
        }

        public void Remove(string slotId)
        {
            if (_entries.RemoveAll(e => e.SlotId == slotId) > 0)
            {
                Revision++;
            }
        }

        public SaveEntry EntryOf(string slotId, SaveDecodeResult head)
        {
            // A newer file whose head this build can still read lists by that head, as a newer version (S6 T6b: it was listed as identical).
            if (head.Failure == LoadFailure.NewerBuild || head.FileVersion > SaveFormat.Version)
            {
                return new SaveEntry(slotId, head.Document?.Header ?? SaveHeader.Unknown, head.Document?.Summary, SaveCompatibility.NewerBuild);
            }

            if (!head.Succeeded)
            {
                return SaveEntry.Damaged(slotId);
            }

            SaveHeader header = head.Document.Header;
            bool same = header.Build == _build.Build && header.Platform == _build.Platform && !head.Migrated;
            return new SaveEntry(slotId, header, head.Document.Summary, same ? SaveCompatibility.Identical : SaveCompatibility.OtherBuild);
        }

        List<SaveEntry> Heads(IReadOnlyList<KeyValuePair<string, string>> files)
        {
            var entries = new List<SaveEntry>(files.Count);
            foreach (KeyValuePair<string, string> file in files)
            {
                entries.Add(file.Value == null ? SaveEntry.Damaged(file.Key) : EntryOf(file.Key, _codec.ReadHeader(file.Value)));
            }

            return entries;
        }

        /// <summary>Newest first: by save time, then id (a stable order for equal times; damaged files last).</summary>
        void Sort()
        {
            _entries.Sort((a, b) => b.SavedUtc != a.SavedUtc ? b.SavedUtc.CompareTo(a.SavedUtc) : string.CompareOrdinal(a.SlotId, b.SlotId));
            Revision++;
        }
    }
}

using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Meta.Saves
{
    /// <summary>A load that completes before it returns (the checkpoint reverts: a menu action, the file read and decoded on the calling thread).</summary>
    public interface IFlightLoadNow
    {
        FlightLoadResult Load(string slotId, ContentPolicy policy);

        /// <summary>Puts an in-memory document in (an autosave whose write has not finished yet); same checks and swap as a file.</summary>
        FlightLoadResult Load(SaveEntry entry, FlightSaveDocument document);
    }

    /// <inheritdoc cref="IFlightLoader"/>
    /// <remarks>
    /// Order, never reversed: read → format (newer refused; older migrated) → decode into fresh objects (any damage: Corrupt, with where) →
    /// content check (missing: refused; changed: refused unless accepted) → only then <see cref="IFlightSwap.Apply"/>. A second load asked
    /// while one is under way is refused as <see cref="LoadFailure.Busy"/>.
    /// </remarks>
    public sealed class FlightLoader : IFlightLoader, IFlightLoadNow
    {
        readonly ISaveStorage _storage;
        readonly IFlightSaveCodec _codec;
        readonly SaveContent _content;
        readonly IFlightSwap _swap;
        readonly ISaveCatalogueIndex _catalogue;
        bool _loading;

        public FlightLoader(ISaveStorage storage, IFlightSaveCodec codec, SaveContent content, IFlightSwap swap, ISaveCatalogueIndex catalogue)
        {
            _storage = storage;
            _codec = codec;
            _content = content;
            _swap = swap;
            _catalogue = catalogue;
        }

        public FlightLoadResult LastLoaded { get; private set; }

        public int LoadCount { get; private set; }

        public LoadRoute LastRoute { get; private set; }

        public async UniTask<FlightLoadResult> LoadAsync(string slotId, ContentPolicy policy, CancellationToken cancellationToken)
        {
            if (_loading)
            {
                return FlightLoadResult.Failed(LoadFailure.Busy);
            }

            _loading = true;
            try
            {
                string text = await _storage.ReadAsync(slotId, cancellationToken);
                if (text == null)
                {
                    return FlightLoadResult.Failed(LoadFailure.NotFound);
                }

                SaveDecodeResult decoded = await UniTask.RunOnThreadPool(() => _codec.Decode(text, _swap.RootTypes), cancellationToken: cancellationToken);
                // Back on the main thread: check, then swap between frames.
                return Finish(slotId, decoded, policy, LoadRoute.Player);
            }
            finally
            {
                _loading = false;
            }
        }

        public FlightLoadResult Load(string slotId, ContentPolicy policy)
        {
            if (_loading)
            {
                return FlightLoadResult.Failed(LoadFailure.Busy);
            }

            if (!_storage.TryRead(slotId, out string text))
            {
                return FlightLoadResult.Failed(LoadFailure.NotFound);
            }

            return Finish(slotId, _codec.Decode(text, _swap.RootTypes), policy, LoadRoute.Revert);
        }

        public FlightLoadResult Load(SaveEntry entry, FlightSaveDocument document)
        {
            // The same guard as the other loads (S6 gate-4 N4): never a swap while an asynchronous load is between its read and its swap.
            if (_loading)
            {
                return FlightLoadResult.Failed(LoadFailure.Busy);
            }

            _swap.Apply(document);
            return Loaded(FlightLoadResult.Loaded(entry, false, 0, null), LoadRoute.Revert);
        }

        FlightLoadResult Finish(string slotId, SaveDecodeResult decoded, ContentPolicy policy, LoadRoute route)
        {
            if (!decoded.Succeeded)
            {
                return decoded.Failure == LoadFailure.Corrupt
                    ? FlightLoadResult.Damaged(decoded.ErrorField, decoded.Line, decoded.Position, decoded.FileVersion)
                    : FlightLoadResult.Failed(decoded.Failure, decoded.FileVersion);
            }

            SaveEntry entry = _catalogue.EntryOf(slotId, decoded);
            if (!decoded.SchemaMatches && entry.Compatibility == SaveCompatibility.Identical)
            {
                // Same build label, another state shape (a development build): loads, but not step-for-step.
                entry = new SaveEntry(slotId, entry.Header, entry.Summary, SaveCompatibility.OtherBuild);
            }

            ContentCheck content = _content.Check(decoded.Document.Content);
            if (content.Failure == LoadFailure.MissingContent || (content.Failure == LoadFailure.ContentChanged && policy == ContentPolicy.RefuseChanged))
            {
                return FlightLoadResult.Content(content.Failure, entry, content.First, content.Count);
            }

            _swap.Apply(decoded.Document);
            return Loaded(FlightLoadResult.Loaded(entry, decoded.Migrated, content.Count, content.First), route);
        }

        FlightLoadResult Loaded(FlightLoadResult result, LoadRoute route)
        {
            LastLoaded = result;
            LastRoute = route;
            LoadCount++;
            return result;
        }
    }
}

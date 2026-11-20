using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Assembly;

namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// The reference <see cref="ICraftLibrary"/>. Opening a craft registers its missing parts with <see cref="IMissingParts"/>
    /// so they load as placeholders. Copy names follow <see cref="DesignNames.Copy"/> until free. A stored file that cannot be
    /// read is listed with its error and never stops the others from listing, saving or naming.
    /// Threading: call it on the main thread. The async forms send only the storage I/O to the thread pool and deserialize and
    /// register on the main thread when it completes (the catalog and the missing-part registry are main-thread state).
    /// </summary>
    public sealed class CraftLibrary : ICraftLibrary
    {
        /// <summary>Longest name (<see cref="DesignNames.MaxLength"/>, the one home).</summary>
        public const int MaxNameLength = DesignNames.MaxLength;

        readonly ICraftStorage _storage;
        readonly ICraftFileSerializer _serializer;
        readonly IStockCrafts _stock;
        readonly IMissingParts _missing;

        public CraftLibrary(ICraftStorage storage, ICraftFileSerializer serializer, IStockCrafts stock, IMissingParts missing)
        {
            _storage = storage;
            _serializer = serializer;
            _stock = stock;
            _missing = missing;
        }

        // ---- synchronous (blocking I/O) -------------------------------------------------------------------------------

        public IReadOnlyList<CraftEntry> List() => Listed(Saved(ReadAll()));

        public CraftSaveResult Save(CraftDocument document)
        {
            if (!TryPrepare(document, Saved(ReadAll()), out string json, out CraftSaveResult refused))
            {
                return refused;
            }

            return Written(document, _storage.Write(document.CraftId, json));
        }

        public CraftSaveResult SaveAs(CraftDocument document, string newCraftId, string name, DateTime nowUtc) => Save(Renamed(document, newCraftId, name, nowUtc));

        public CraftLoadResult Open(string craftId)
        {
            if (TryGetStock(craftId, out CraftDocument stock))
            {
                return StockCopy(stock, Saved(ReadAll()));
            }

            return _storage.TryRead(craftId, out string content) ? Opened(content) : CraftLoadResult.Failed(CraftLoadError.UnknownCraft);
        }

        public CraftSaveResult Duplicate(string craftId, string newCraftId, DateTime nowUtc)
        {
            CraftLoadResult opened = TryGetStock(craftId, out CraftDocument stock) ? AsIs(stock) : Open(craftId);
            if (!opened.Succeeded)
            {
                return CraftSaveResult.Failed(opened.Error);
            }

            List<CraftEntry> saved = Saved(ReadAll());
            return Save(Renamed(opened.Document, newCraftId, CopyName(opened.Document.Name, saved), nowUtc));
        }

        public CraftLoadError Delete(string craftId)
        {
            if (IsStock(craftId))
            {
                return CraftLoadError.ReadOnlyStock;
            }

            return _storage.Delete(craftId) ? CraftLoadError.None : CraftLoadError.UnknownCraft;
        }

        public bool IsNameInUse(string name, string exceptCraftId) => IsNameInUse(name, exceptCraftId, Saved(ReadAll()));

        // ---- asynchronous (I/O on the thread pool, the rest on the main thread) -----------------------------------------

        public async UniTask<IReadOnlyList<CraftEntry>> ListAsync(CancellationToken cancellationToken) =>
            Listed(Saved(await ReadAllAsync(cancellationToken)));

        public async UniTask<CraftSaveResult> SaveAsync(CraftDocument document, CancellationToken cancellationToken)
        {
            List<KeyValuePair<string, string>> files = await ReadAllAsync(cancellationToken);
            if (!TryPrepare(document, Saved(files), out string json, out CraftSaveResult refused))
            {
                return refused;
            }

            return Written(document, await _storage.WriteAsync(document.CraftId, json, cancellationToken));
        }

        public UniTask<CraftSaveResult> SaveAsAsync(CraftDocument document, string newCraftId, string name, DateTime nowUtc, CancellationToken cancellationToken) =>
            SaveAsync(Renamed(document, newCraftId, name, nowUtc), cancellationToken);

        public async UniTask<CraftLoadResult> OpenAsync(string craftId, CancellationToken cancellationToken)
        {
            if (TryGetStock(craftId, out CraftDocument stock))
            {
                return StockCopy(stock, Saved(await ReadAllAsync(cancellationToken)));
            }

            string content = await _storage.ReadAsync(craftId, cancellationToken);
            return content != null ? Opened(content) : CraftLoadResult.Failed(CraftLoadError.UnknownCraft);
        }

        public async UniTask<bool> IsNameInUseAsync(string name, string exceptCraftId, CancellationToken cancellationToken) =>
            IsNameInUse(name, exceptCraftId, Saved(await ReadAllAsync(cancellationToken)));

        public async UniTask<CraftSaveResult> DuplicateAsync(string craftId, string newCraftId, DateTime nowUtc, CancellationToken cancellationToken)
        {
            CraftLoadResult opened = TryGetStock(craftId, out CraftDocument stock) ? AsIs(stock) : await OpenAsync(craftId, cancellationToken);
            if (!opened.Succeeded)
            {
                return CraftSaveResult.Failed(opened.Error);
            }

            List<CraftEntry> saved = Saved(await ReadAllAsync(cancellationToken));
            return await SaveAsync(Renamed(opened.Document, newCraftId, CopyName(opened.Document.Name, saved), nowUtc), cancellationToken);
        }

        // ---- shared rules (main thread) -------------------------------------------------------------------------------

        /// <summary>Stock first (their order), then readable saved crafts by last edit (newest first), then unreadable files by id.</summary>
        IReadOnlyList<CraftEntry> Listed(List<CraftEntry> saved)
        {
            var entries = new List<CraftEntry>();
            for (int i = 0; i < _stock.Stock.Count; i++)
            {
                CraftDocument stock = _stock.Stock[i];
                entries.Add(new CraftEntry(stock.CraftId, stock.Name, stock.EditedUtc, stock.Summary, true));
            }

            saved.Sort((a, b) =>
            {
                if (a.IsReadable != b.IsReadable)
                {
                    return a.IsReadable ? -1 : 1;
                }

                int byTime = b.EditedUtc.CompareTo(a.EditedUtc);
                int byName = byTime != 0 ? byTime : string.CompareOrdinal(a.Name, b.Name);
                return byName != 0 ? byName : string.CompareOrdinal(a.CraftId, b.CraftId);
            });
            entries.AddRange(saved);
            return entries;
        }

        bool TryPrepare(CraftDocument document, List<CraftEntry> saved, out string json, out CraftSaveResult refused)
        {
            json = null;
            refused = default;
            if (string.IsNullOrEmpty(document.CraftId))
            {
                refused = CraftSaveResult.Failed(CraftLoadError.UnknownCraft);
                return false;
            }

            if (IsStock(document.CraftId))
            {
                refused = CraftSaveResult.Failed(CraftLoadError.ReadOnlyStock);
                return false;
            }

            if (!DesignNames.IsValid(document.Name))
            {
                refused = CraftSaveResult.Failed(CraftLoadError.InvalidName);
                return false;
            }

            if (IsNameInUse(document.Name, document.CraftId, saved))
            {
                refused = CraftSaveResult.Failed(CraftLoadError.NameInUse);
                return false;
            }

            json = _serializer.Serialize(document);
            return true;
        }

        static CraftSaveResult Written(CraftDocument document, bool written) =>
            written
                ? new CraftSaveResult(new CraftEntry(document.CraftId, DesignNames.Normalise(document.Name), document.EditedUtc, document.Summary, false), CraftLoadError.None)
                : CraftSaveResult.Failed(CraftLoadError.StorageFailed);

        static CraftDocument Renamed(CraftDocument document, string newCraftId, string name, DateTime nowUtc) =>
            new CraftDocument(newCraftId, document.Description, nowUtc, nowUtc, document.GameVersion, document.TargetId, document.Summary,
                document.Design.WithName(name));

        /// <summary>Deserializes <paramref name="content"/> and registers its missing parts as placeholders.</summary>
        CraftLoadResult Opened(string content)
        {
            CraftLoadResult result = _serializer.Deserialize(content);
            for (int i = 0; i < result.MissingParts.Count; i++)
            {
                _missing.Register(result.MissingParts[i].PartId, result.MissingParts[i].RecordedDryMass);
            }

            return result;
        }

        CraftLoadResult StockCopy(CraftDocument stock, List<CraftEntry> saved) =>
            AsIs(stock.With(string.Empty, stock.Design.WithName(CopyName(stock.Name, saved)), stock.EditedUtc));

        CraftLoadResult AsIs(CraftDocument document) => new CraftLoadResult(document, null, _serializer.CurrentFormatVersion, CraftLoadError.None);

        List<KeyValuePair<string, string>> ReadAll()
        {
            var files = new List<KeyValuePair<string, string>>();
            IReadOnlyList<string> ids = _storage.ListIds();
            for (int i = 0; i < ids.Count; i++)
            {
                files.Add(new KeyValuePair<string, string>(ids[i], _storage.TryRead(ids[i], out string content) ? content : null));
            }

            return files;
        }

        async UniTask<List<KeyValuePair<string, string>>> ReadAllAsync(CancellationToken cancellationToken)
        {
            var files = new List<KeyValuePair<string, string>>();
            IReadOnlyList<string> ids = await _storage.ListIdsAsync(cancellationToken);
            for (int i = 0; i < ids.Count; i++)
            {
                files.Add(new KeyValuePair<string, string>(ids[i], await _storage.ReadAsync(ids[i], cancellationToken)));
            }

            return files;
        }

        /// <summary>An entry per stored file: readable ones with their name and summary, the rest with the error (never a throw).</summary>
        List<CraftEntry> Saved(List<KeyValuePair<string, string>> files)
        {
            var entries = new List<CraftEntry>(files.Count);
            for (int i = 0; i < files.Count; i++)
            {
                string id = files[i].Key;
                CraftLoadResult result = files[i].Value != null ? _serializer.Deserialize(files[i].Value) : CraftLoadResult.Failed(CraftLoadError.Unreadable);
                entries.Add(result.Succeeded
                    ? new CraftEntry(id, result.Document.Name, result.Document.EditedUtc, result.Document.Summary, false)
                    : new CraftEntry(id, string.Empty, default, default, false, result.Error));
            }

            return entries;
        }

        static bool IsNameInUse(string name, string exceptCraftId, List<CraftEntry> saved)
        {
            string trimmed = DesignNames.Normalise(name);
            for (int i = 0; i < saved.Count; i++)
            {
                if (saved[i].IsReadable && saved[i].CraftId != exceptCraftId && string.Equals(saved[i].Name, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        static string CopyName(string name, List<CraftEntry> saved)
        {
            for (int n = 1; ; n++)
            {
                string candidate = DesignNames.Copy(name, n);
                if (!IsNameInUse(candidate, null, saved))
                {
                    return candidate;
                }
            }
        }

        bool IsStock(string craftId) => TryGetStock(craftId, out _);

        bool TryGetStock(string craftId, out CraftDocument stock)
        {
            for (int i = 0; i < _stock.Stock.Count; i++)
            {
                if (_stock.Stock[i].CraftId == craftId)
                {
                    stock = _stock.Stock[i];
                    return true;
                }
            }

            stock = null;
            return false;
        }
    }
}

using System;
using System.Collections.Generic;
using Spatium.Core.Assembly;

namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// The reference <see cref="ICraftLibrary"/>. Opening a craft registers its missing parts with <see cref="IMissingParts"/>
    /// so they load as placeholders. Copy names are <c>"&lt;name&gt; copy"</c>, then <c>"&lt;name&gt; copy 2"</c>, … until
    /// free (cut to the 48-character limit).
    /// </summary>
    public sealed class CraftLibrary : ICraftLibrary
    {
        public const int MaxNameLength = 48;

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

        public IReadOnlyList<CraftEntry> List()
        {
            var entries = new List<CraftEntry>();
            for (int i = 0; i < _stock.Stock.Count; i++)
            {
                CraftDocument stock = _stock.Stock[i];
                entries.Add(new CraftEntry(stock.CraftId, stock.Name, stock.EditedUtc, stock.Summary, true));
            }

            List<CraftEntry> saved = Saved();
            saved.Sort((a, b) =>
            {
                int byTime = b.EditedUtc.CompareTo(a.EditedUtc);
                return byTime != 0 ? byTime : string.CompareOrdinal(a.Name, b.Name);
            });
            entries.AddRange(saved);
            return entries;
        }

        public CraftSaveResult Save(CraftDocument document)
        {
            if (string.IsNullOrEmpty(document.CraftId))
            {
                return CraftSaveResult.Failed(CraftLoadError.UnknownCraft);
            }

            if (IsStock(document.CraftId))
            {
                return CraftSaveResult.Failed(CraftLoadError.ReadOnlyStock);
            }

            string name = document.Name?.Trim() ?? string.Empty;
            if (name.Length < 1 || name.Length > MaxNameLength)
            {
                return CraftSaveResult.Failed(CraftLoadError.InvalidName);
            }

            if (IsNameInUse(name, document.CraftId))
            {
                return CraftSaveResult.Failed(CraftLoadError.NameInUse);
            }

            if (!_storage.Write(document.CraftId, _serializer.Serialize(document)))
            {
                return CraftSaveResult.Failed(CraftLoadError.StorageFailed);
            }

            return new CraftSaveResult(new CraftEntry(document.CraftId, name, document.EditedUtc, document.Summary, false), CraftLoadError.None);
        }

        public CraftSaveResult SaveAs(CraftDocument document, string newCraftId, string name, DateTime nowUtc) =>
            Save(new CraftDocument(newCraftId, document.Description, nowUtc, nowUtc, document.GameVersion, document.TargetId, document.Summary,
                document.Design.WithName(name)));

        public CraftLoadResult Open(string craftId)
        {
            if (TryGetStock(craftId, out CraftDocument stock))
            {
                CraftDocument copy = stock.With(string.Empty, stock.Design.WithName(CopyName(stock.Name)), stock.EditedUtc);
                return new CraftLoadResult(copy, null, _serializer.CurrentFormatVersion, CraftLoadError.None);
            }

            if (!_storage.TryRead(craftId, out string content))
            {
                return CraftLoadResult.Failed(CraftLoadError.UnknownCraft);
            }

            CraftLoadResult result = _serializer.Deserialize(content);
            for (int i = 0; i < result.MissingParts.Count; i++)
            {
                _missing.Register(result.MissingParts[i].PartId, result.MissingParts[i].RecordedDryMass);
            }

            return result;
        }

        public CraftSaveResult Duplicate(string craftId, string newCraftId, DateTime nowUtc)
        {
            CraftLoadResult opened = TryGetStock(craftId, out CraftDocument stock)
                ? new CraftLoadResult(stock, null, _serializer.CurrentFormatVersion, CraftLoadError.None)
                : Open(craftId);
            if (!opened.Succeeded)
            {
                return CraftSaveResult.Failed(opened.Error);
            }

            CraftDocument source = opened.Document;
            return SaveAs(source, newCraftId, CopyName(source.Name), nowUtc);
        }

        public CraftLoadError Delete(string craftId)
        {
            if (IsStock(craftId))
            {
                return CraftLoadError.ReadOnlyStock;
            }

            return _storage.Delete(craftId) ? CraftLoadError.None : CraftLoadError.UnknownCraft;
        }

        public bool IsNameInUse(string name, string exceptCraftId)
        {
            string trimmed = name?.Trim() ?? string.Empty;
            List<CraftEntry> saved = Saved();
            for (int i = 0; i < saved.Count; i++)
            {
                if (saved[i].CraftId != exceptCraftId && string.Equals(saved[i].Name, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        List<CraftEntry> Saved()
        {
            var entries = new List<CraftEntry>();
            IReadOnlyList<string> ids = _storage.ListIds();
            for (int i = 0; i < ids.Count; i++)
            {
                if (!_storage.TryRead(ids[i], out string content))
                {
                    continue;
                }

                CraftLoadResult result = _serializer.Deserialize(content);
                if (result.Succeeded)
                {
                    entries.Add(new CraftEntry(ids[i], result.Document.Name, result.Document.EditedUtc, result.Document.Summary, false));
                }
            }

            return entries;
        }

        string CopyName(string name)
        {
            string baseName = (name ?? string.Empty) + " copy";
            for (int n = 1; ; n++)
            {
                string candidate = n == 1 ? baseName : baseName + " " + n;
                if (candidate.Length > MaxNameLength)
                {
                    string suffix = n == 1 ? " copy" : " copy " + n;
                    candidate = (name ?? string.Empty).Substring(0, Math.Max(0, MaxNameLength - suffix.Length)) + suffix;
                }

                if (!IsNameInUse(candidate, null))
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

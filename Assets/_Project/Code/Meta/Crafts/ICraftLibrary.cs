using System;
using System.Collections.Generic;

namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// The player's craft files and the stock vehicles (UX §11) over an injected <see cref="ICraftStorage"/>. Names are
    /// 1–48 characters and unique among saved crafts. Stock entries are read-only and open as unsaved copies. Ids and
    /// timestamps come from the caller.
    /// </summary>
    public interface ICraftLibrary
    {
        /// <summary>Stock first (their order), then saved crafts by last edit, newest first. Unreadable files are skipped.</summary>
        IReadOnlyList<CraftEntry> List();

        /// <summary>Saves <paramref name="document"/> under its id (new or replacing the same id).</summary>
        CraftSaveResult Save(CraftDocument document);

        /// <summary>Saves <paramref name="document"/> under a new id and name (<c>Ctrl+Shift+S</c>).</summary>
        CraftSaveResult SaveAs(CraftDocument document, string newCraftId, string name, DateTime nowUtc);

        /// <summary>
        /// Opens a craft. A stock craft opens as an unsaved copy (empty id, named <c>"&lt;name&gt; copy"</c>); missing parts
        /// are reported in the result.
        /// </summary>
        CraftLoadResult Open(string craftId);

        /// <summary>Copies a saved or stock craft to a new saved craft named <c>"&lt;name&gt; copy"</c> (numbered if taken).</summary>
        CraftSaveResult Duplicate(string craftId, string newCraftId, DateTime nowUtc);

        /// <summary>Deletes a saved craft (stock refused).</summary>
        CraftLoadError Delete(string craftId);

        /// <summary>True if a saved craft other than <paramref name="exceptCraftId"/> is called <paramref name="name"/> (case-insensitive).</summary>
        bool IsNameInUse(string name, string exceptCraftId);
    }
}

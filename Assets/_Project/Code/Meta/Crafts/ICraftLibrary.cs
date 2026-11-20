using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// The player's craft files and the stock vehicles (UX §11) over an injected <see cref="ICraftStorage"/>. Names follow
    /// <c>Spatium.Core.Assembly.DesignNames</c> (1–48 characters) and are unique among saved crafts. Stock entries are
    /// read-only and open as unsaved copies. Ids and timestamps come from the caller.
    /// <para><b>Threading:</b> main thread only. The UI calls the <c>…Async</c> forms: they put only the file I/O on the thread
    /// pool and deserialize, register missing parts and answer on the main thread. The synchronous forms block on the I/O
    /// (tests, tools).</para>
    /// </summary>
    public interface ICraftLibrary
    {
        /// <summary>
        /// Stock first (their order), then saved crafts by last edit, newest first, then files that cannot be read
        /// (<see cref="CraftEntry.Error"/> set) by id. One bad file never hides the others.
        /// </summary>
        IReadOnlyList<CraftEntry> List();

        /// <summary>Saves <paramref name="document"/> under its id (new or replacing the same id).</summary>
        CraftSaveResult Save(CraftDocument document);

        /// <summary>Saves <paramref name="document"/> under a new id and name (<c>Ctrl+Shift+S</c>).</summary>
        CraftSaveResult SaveAs(CraftDocument document, string newCraftId, string name, DateTime nowUtc);

        /// <summary>
        /// Opens a craft. A stock craft opens as an unsaved copy (empty id, named <c>"&lt;name&gt; copy"</c>); missing parts
        /// are reported in the result and registered as placeholders.
        /// </summary>
        CraftLoadResult Open(string craftId);

        /// <summary>Copies a saved or stock craft to a new saved craft named <c>"&lt;name&gt; copy"</c> (numbered if taken).</summary>
        CraftSaveResult Duplicate(string craftId, string newCraftId, DateTime nowUtc);

        /// <summary>Deletes a saved craft (stock refused).</summary>
        CraftLoadError Delete(string craftId);

        /// <summary>True if a readable saved craft other than <paramref name="exceptCraftId"/> is called <paramref name="name"/> (case-insensitive).</summary>
        bool IsNameInUse(string name, string exceptCraftId);

        /// <summary><see cref="List"/> with the I/O off the main thread.</summary>
        UniTask<IReadOnlyList<CraftEntry>> ListAsync(CancellationToken cancellationToken);

        /// <summary><see cref="Save"/> with the I/O off the main thread.</summary>
        UniTask<CraftSaveResult> SaveAsync(CraftDocument document, CancellationToken cancellationToken);

        /// <summary><see cref="SaveAs"/> with the I/O off the main thread.</summary>
        UniTask<CraftSaveResult> SaveAsAsync(CraftDocument document, string newCraftId, string name, DateTime nowUtc, CancellationToken cancellationToken);

        /// <summary><see cref="Open"/> with the I/O off the main thread (deserialized and registered on the main thread).</summary>
        UniTask<CraftLoadResult> OpenAsync(string craftId, CancellationToken cancellationToken);

        /// <summary><see cref="IsNameInUse"/> with the I/O off the main thread (the UI's form: naming, renaming, a new design's name).</summary>
        UniTask<bool> IsNameInUseAsync(string name, string exceptCraftId, CancellationToken cancellationToken);

        /// <summary><see cref="Duplicate"/> with the I/O off the main thread.</summary>
        UniTask<CraftSaveResult> DuplicateAsync(string craftId, string newCraftId, DateTime nowUtc, CancellationToken cancellationToken);
    }
}

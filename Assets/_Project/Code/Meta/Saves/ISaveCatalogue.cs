using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// The saves on disk, as the save/load screens and <c>F9</c> list them (living-vehicle UX §11.2–§11.3): every save's
    /// <see cref="SaveEntry"/> read from its header (never its state), newest first; a damaged file is listed as
    /// <see cref="SaveCompatibility.Damaged"/> so it can be deleted, and never hides the others. Kept current by the saver (a save adds
    /// or replaces its entry at once); <see cref="RefreshAsync"/> re-reads the folder off the main thread (on opening the screens).
    /// Main thread.
    /// </summary>
    public interface ISaveCatalogue
    {
        /// <summary>Every save, newest first (by save time, then id).</summary>
        IReadOnlyList<SaveEntry> Entries { get; }

        /// <summary>Moves on every change to <see cref="Entries"/> (presenters poll it).</summary>
        int Revision { get; }

        /// <summary>Re-reads every save's header off the main thread; the list changes when it completes.</summary>
        UniTask RefreshAsync(CancellationToken cancellationToken);

        /// <summary>Deletes a save (and its sidecars); false if it did not exist or could not be removed.</summary>
        UniTask<bool> DeleteAsync(string slotId, CancellationToken cancellationToken);

        /// <summary>The newest loadable quick or auto save of <paramref name="flightId"/> (what <c>F9</c> loads).</summary>
        bool TryGetNewest(string flightId, out SaveEntry entry);

        /// <summary>The newest loadable save of <paramref name="flightId"/> of any kind, named ones included (what a failed leave points back to).</summary>
        bool TryGetNewestLoadable(string flightId, out SaveEntry entry);

        /// <summary>The named save called <paramref name="name"/> (exact), for the overwrite question.</summary>
        bool TryGetNamed(string name, out SaveEntry entry);
    }
}

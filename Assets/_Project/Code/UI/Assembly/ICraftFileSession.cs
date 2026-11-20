using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Assembly;
using Spatium.Meta.Crafts;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The craft file behind the hall's design (vehicle-assembly UX §11): which file it is, whether it has unsaved changes,
    /// and the file operations — new, open, save, save as, replace, delete, rename. File operations are not undo steps; opening
    /// and new replace the design and clear its history. Reads and writes go through the library's async forms (I/O off the
    /// main thread). One operation runs at a time: every operation asked while another runs (<see cref="IsBusy"/>) is refused
    /// with <see cref="CraftLoadError.Busy"/> before it changes anything. Names are checked against the last craft listing the
    /// session read (<see cref="ListAsync"/>; refreshed by every save and delete), never by reading files on the main thread.
    /// Poll <see cref="Revision"/>.
    /// </summary>
    public interface ICraftFileSession
    {
        /// <summary>Increments whenever the file, its dirty state, the last result or the busy state changes.</summary>
        int Revision { get; }

        /// <summary>True while a file operation is under way (any other is refused with <see cref="CraftLoadError.Busy"/>).</summary>
        bool IsBusy { get; }

        /// <summary>The saved file's id; empty while the design has never been saved (a new design or a stock copy).</summary>
        string CraftId { get; }

        /// <summary>The design's name (the craft's name).</summary>
        string Name { get; }

        /// <summary>True when the design differs from the file (or has parts and no file yet): the top bar shows <c>•</c>.</summary>
        bool IsDirty { get; }

        /// <summary>The last finished file operation's result (a <see cref="CraftLoadError.Busy"/> refusal is only returned, not recorded).</summary>
        CraftLoadError LastError { get; }

        /// <summary>Which operation <see cref="LastError"/> belongs to.</summary>
        CraftFileOperation LastOperation { get; }

        /// <summary>Increments each time a file operation finishes (its result is <see cref="LastError"/>, <see cref="LastOperation"/>).</summary>
        int ResultRevision { get; }

        /// <summary>Parts the last opened file names that no longer exist (they load as placeholders).</summary>
        IReadOnlyList<MissingPartRecord> LastMissingParts { get; }

        /// <summary>Tweakable values the last opened file had out of range, and what was used instead.</summary>
        IReadOnlyList<TweakableRepair> LastRepairs { get; }

        /// <summary>
        /// The craft list: stock first, then saved crafts by last edit, then unreadable files (<see cref="CraftEntry.Error"/>). The
        /// session keeps it as the listing names are checked against.
        /// </summary>
        UniTask<IReadOnlyList<CraftEntry>> ListAsync(CancellationToken cancellation);

        /// <summary>A new empty design (<c>Ctrl+N</c>), unsaved, named <c>Untitled vehicle n</c> after the last listing.</summary>
        CraftLoadError New();

        /// <summary>Opens a craft (a stock craft opens as an unsaved copy); its target becomes the screen's target.</summary>
        UniTask<CraftLoadError> OpenAsync(string craftId, CancellationToken cancellation);

        /// <summary>Saves to the current file; a design without one is saved as a new file under its name (<c>Ctrl+S</c>).</summary>
        UniTask<CraftLoadError> SaveAsync(CancellationToken cancellation);

        /// <summary>
        /// Saves under a new file and <paramref name="name"/> (<c>Ctrl+Shift+S</c>); refused when another craft has the name. The
        /// design is renamed only once the operation has started.
        /// </summary>
        UniTask<CraftLoadError> SaveAsAsync(string name, CancellationToken cancellation);

        /// <summary>Saves over the saved craft <paramref name="craftId"/> called <paramref name="name"/> (the overwrite confirm of a save as).</summary>
        UniTask<CraftLoadError> SaveOverAsync(string craftId, string name, CancellationToken cancellation);

        /// <summary>Deletes a saved craft (not undoable; stock refused).</summary>
        UniTask<CraftLoadError> DeleteAsync(string craftId, CancellationToken cancellation);

        /// <summary>The readable saved craft called <paramref name="name"/> (case-insensitive) in <paramref name="entries"/>, other than the current file; empty when none.</summary>
        string FindByName(IReadOnlyList<CraftEntry> entries, string name);

        /// <summary>Renames the design (one undo step); refused names leave it as it is.</summary>
        CraftLoadError Rename(string name);
    }
}

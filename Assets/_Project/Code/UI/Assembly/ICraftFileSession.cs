using System.Collections.Generic;
using Spatium.Meta.Crafts;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The craft file behind the hall's design (vehicle-assembly UX §11): which file it is, whether it has unsaved changes,
    /// and the file operations — new, open, save, save as, replace, delete. File operations are not undo steps; opening and
    /// new replace the design and clear its history. Poll <see cref="Revision"/>.
    /// </summary>
    public interface ICraftFileSession
    {
        /// <summary>Increments whenever the file, its dirty state, the last result or the listing changes.</summary>
        int Revision { get; }

        /// <summary>The saved file's id; empty while the design has never been saved (a new design or a stock copy).</summary>
        string CraftId { get; }

        /// <summary>The design's name (the craft's name).</summary>
        string Name { get; }

        /// <summary>True when the design differs from the file (or has parts and no file yet): the top bar shows <c>•</c>.</summary>
        bool IsDirty { get; }

        /// <summary>The last file operation's result.</summary>
        CraftLoadError LastError { get; }

        /// <summary>Parts the last opened file names that no longer exist (they load as placeholders).</summary>
        IReadOnlyList<MissingPartRecord> LastMissingParts { get; }

        /// <summary>The craft list: stock first, then saved crafts by last edit (read from disk on each call).</summary>
        IReadOnlyList<CraftEntry> List();

        /// <summary>A new empty design (<c>Ctrl+N</c>), unsaved.</summary>
        void New();

        /// <summary>Opens a craft (a stock craft opens as an unsaved copy); its target becomes the screen's target.</summary>
        CraftLoadError Open(string craftId);

        /// <summary>Saves to the current file; a design without one is saved as a new file under its name (<c>Ctrl+S</c>).</summary>
        CraftLoadError Save();

        /// <summary>Saves under a new file and <paramref name="name"/> (<c>Ctrl+Shift+S</c>); refused when another craft has the name.</summary>
        CraftLoadError SaveAs(string name);

        /// <summary>Saves over the saved craft <paramref name="craftId"/> (the overwrite confirm of a save as), taking its name.</summary>
        CraftLoadError SaveOver(string craftId);

        /// <summary>Deletes a saved craft (not undoable; stock refused).</summary>
        CraftLoadError Delete(string craftId);

        /// <summary>The saved craft called <paramref name="name"/> (case-insensitive), other than the current file; empty when none.</summary>
        string FindByName(string name);

        /// <summary>Renames the design (one undo step); refused names leave it as it is.</summary>
        CraftLoadError Rename(string name);
    }
}

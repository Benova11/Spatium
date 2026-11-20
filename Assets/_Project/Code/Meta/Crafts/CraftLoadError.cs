namespace Spatium.Meta.Crafts
{
    /// <summary>Why a craft could not be loaded or saved (stable values; the UI words them).</summary>
    public enum CraftLoadError
    {
        None = 0,
        /// <summary>Not JSON, or not a craft record.</summary>
        Unreadable = 1,
        /// <summary>Written by a newer game (format version above the current one).</summary>
        NewerFormat = 2,
        /// <summary>No craft with that id.</summary>
        UnknownCraft = 3,
        /// <summary>Another craft has the name.</summary>
        NameInUse = 4,
        /// <summary>The name is empty or longer than <c>DesignNames.MaxLength</c> (48) characters.</summary>
        InvalidName = 5,
        /// <summary>Stock crafts are read-only (save as a copy).</summary>
        ReadOnlyStock = 6,
        /// <summary>The storage refused the write (disk full, permissions).</summary>
        StorageFailed = 7,
        /// <summary>Refused because another file operation is still running (nothing was done; ask again when it ends).</summary>
        Busy = 8,
    }
}

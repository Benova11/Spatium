using System;

namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// One card of the craft list (UX §11 <c>crafts[]</c>); the thumbnail is the engine side's sidecar PNG under the same id.
    /// A stored file that cannot be read is listed too, with its <see cref="Error"/> (no name, no summary), so the player
    /// sees it and can delete it.
    /// </summary>
    public sealed class CraftEntry
    {
        public CraftEntry(string craftId, string name, DateTime editedUtc, CraftSummary summary, bool isStock, CraftLoadError error = CraftLoadError.None)
        {
            CraftId = craftId;
            Name = name;
            EditedUtc = editedUtc;
            Summary = summary;
            IsStock = isStock;
            Error = error;
        }

        public string CraftId { get; }
        public string Name { get; }
        public DateTime EditedUtc { get; }
        public CraftSummary Summary { get; }
        /// <summary>A read-only stock vehicle (opens as an unsaved copy).</summary>
        public bool IsStock { get; }
        /// <summary>Why the stored file could not be read (<see cref="CraftLoadError.Unreadable"/>, <see cref="CraftLoadError.NewerFormat"/>); None when it reads.</summary>
        public CraftLoadError Error { get; }
        public bool IsReadable => Error == CraftLoadError.None;
    }
}

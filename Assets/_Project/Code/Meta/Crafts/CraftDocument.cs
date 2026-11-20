using System;
using Spatium.Core.Assembly;

namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// A craft file's content (immutable): the design plus its file metadata. The name is the design's. Timestamps are
    /// supplied by the caller (UTC; nothing here reads a clock). <see cref="CraftId"/> is empty for an unsaved design.
    /// </summary>
    public sealed class CraftDocument
    {
        public CraftDocument(string craftId, string description, DateTime createdUtc, DateTime editedUtc, string gameVersion, string targetId,
            CraftSummary summary, VehicleDesign design)
        {
            CraftId = craftId ?? string.Empty;
            Description = description ?? string.Empty;
            CreatedUtc = createdUtc;
            EditedUtc = editedUtc;
            GameVersion = gameVersion ?? string.Empty;
            TargetId = targetId ?? MissionTargetDefinition.None.Id;
            Summary = summary;
            Design = design ?? throw new ArgumentNullException(nameof(design));
        }

        /// <summary>The file's stable id (a GUID string chosen by the caller); empty when never saved.</summary>
        public string CraftId { get; }
        /// <summary>The design's name (1–48 characters, unique in the library).</summary>
        public string Name => Design.Name;
        public string Description { get; }
        public DateTime CreatedUtc { get; }
        public DateTime EditedUtc { get; }
        /// <summary>The game version that wrote the file (informational).</summary>
        public string GameVersion { get; }
        /// <summary>The selected <see cref="MissionTargetDefinition.Id"/> (custom targets are not restored).</summary>
        public string TargetId { get; }
        public CraftSummary Summary { get; }
        public VehicleDesign Design { get; }

        /// <summary>A copy under another id, design and edit time.</summary>
        public CraftDocument With(string craftId, VehicleDesign design, DateTime editedUtc) =>
            new CraftDocument(craftId, Description, CreatedUtc, editedUtc, GameVersion, TargetId, Summary, design);
    }
}

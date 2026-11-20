using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// The craft file's JSON record, current format (<see cref="CraftFileSerializer.FormatVersion"/>; UX §11 names). Attachments
    /// by node ids, roll steps and radial offsets — never positions. The deployed-preview flag is not saved (visual only).
    /// </summary>
    public sealed class CraftRecord
    {
        [JsonProperty("format_version")] public int FormatVersion;
        [JsonProperty("craft_id")] public string CraftId;
        [JsonProperty("name")] public string Name;
        [JsonProperty("description")] public string Description;
        [JsonProperty("created_utc")] public DateTime CreatedUtc;
        [JsonProperty("edited_utc")] public DateTime EditedUtc;
        [JsonProperty("game_version")] public string GameVersion;
        [JsonProperty("target")] public string Target;
        [JsonProperty("summary")] public CraftSummaryRecord Summary;
        [JsonProperty("root_index")] public int RootIndex = -1;
        [JsonProperty("next_index")] public int NextIndex;
        [JsonProperty("next_symmetry_group")] public int NextSymmetryGroup = 1;
        [JsonProperty("parts")] public List<CraftPartRecord> Parts = new List<CraftPartRecord>();
        /// <summary>Written for readers of the file; derived again on load (parts with no parent that are not the root).</summary>
        [JsonProperty("loose_roots")] public List<int> LooseRoots = new List<int>();
        [JsonProperty("staging")] public CraftStagingRecord Staging = new CraftStagingRecord();
    }
}

using System.Collections.Generic;
using Newtonsoft.Json;

namespace Spatium.Meta.Crafts
{
    /// <summary>One activation: part indices, the read-out condition and an optional role label.</summary>
    public sealed class CraftStageRecord
    {
        [JsonProperty("part_indices")] public List<int> PartIndices = new List<int>();
        [JsonProperty("conditions")] public CraftConditionRecord Conditions = new CraftConditionRecord();

        /// <summary>The activation's authored role label (UX return-and-entry §6.3); absent for the default from its parts (optional: older files read as default).</summary>
        [JsonProperty("role", NullValueHandling = NullValueHandling.Ignore)] public string Role;
    }
}

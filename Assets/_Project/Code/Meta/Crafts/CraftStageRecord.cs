using System.Collections.Generic;
using Newtonsoft.Json;

namespace Spatium.Meta.Crafts
{
    /// <summary>One activation: part indices and the read-out condition.</summary>
    public sealed class CraftStageRecord
    {
        [JsonProperty("part_indices")] public List<int> PartIndices = new List<int>();
        [JsonProperty("conditions")] public CraftConditionRecord Conditions = new CraftConditionRecord();
    }
}

using System.Collections.Generic;
using Newtonsoft.Json;

namespace Spatium.Meta.Crafts
{
    /// <summary>The stage list.</summary>
    public sealed class CraftStagingRecord
    {
        [JsonProperty("auto")] public bool Auto = true;
        [JsonProperty("stages")] public List<CraftStageRecord> Stages = new List<CraftStageRecord>();
    }
}

using System.Collections.Generic;
using Newtonsoft.Json;

namespace Spatium.Meta.Crafts
{
    /// <summary>The stage list and its payload marker.</summary>
    public sealed class CraftStagingRecord
    {
        /// <summary><see cref="AscentStageLimit"/> of a craft without payload stages.</summary>
        public const int NoLimit = -1;

        /// <summary><see cref="AscentStageLimit"/> of a craft none of whose stages is the ascent's.</summary>
        public const int NoAscentStages = -2;

        [JsonProperty("auto")] public bool Auto = true;
        [JsonProperty("stages")] public List<CraftStageRecord> Stages = new List<CraftStageRecord>();

        /// <summary>The last stage a flight program may fire (index into <see cref="Stages"/>); <see cref="NoLimit"/> for all (format 2).</summary>
        [JsonProperty("ascent_stage_limit")] public int AscentStageLimit = NoLimit;
    }
}

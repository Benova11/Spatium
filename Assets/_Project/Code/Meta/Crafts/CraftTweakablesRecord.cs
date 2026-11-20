using System.Collections.Generic;
using Newtonsoft.Json;

namespace Spatium.Meta.Crafts
{
    /// <summary>A part's saved tweakables.</summary>
    public sealed class CraftTweakablesRecord
    {
        [JsonProperty("fills")] public List<CraftFillRecord> Fills = new List<CraftFillRecord>();
        [JsonProperty("thrust_limit")] public double ThrustLimit = 1.0;
    }
}

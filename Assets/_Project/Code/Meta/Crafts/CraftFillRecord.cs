using Newtonsoft.Json;

namespace Spatium.Meta.Crafts
{
    /// <summary>A tank fill: resource id and fraction 0..1.</summary>
    public sealed class CraftFillRecord
    {
        [JsonProperty("resource")] public string Resource;
        [JsonProperty("fraction")] public double Fraction;
    }
}

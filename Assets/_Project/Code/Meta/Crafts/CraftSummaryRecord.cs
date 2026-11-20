using Newtonsoft.Json;

namespace Spatium.Meta.Crafts
{
    /// <summary>The list card's figures.</summary>
    public sealed class CraftSummaryRecord
    {
        [JsonProperty("part_count")] public int PartCount;
        [JsonProperty("height_m")] public double Height;
        [JsonProperty("mass_wet_kg")] public double MassWet;
        [JsonProperty("delta_v_vac_mps")] public double DeltaVVacuum;
    }
}

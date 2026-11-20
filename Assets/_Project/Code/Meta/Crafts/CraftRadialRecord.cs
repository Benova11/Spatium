using Newtonsoft.Json;

namespace Spatium.Meta.Crafts
{
    /// <summary>A radial offset of the parent's node (turn about and shift along the parent's +Z).</summary>
    public sealed class CraftRadialRecord
    {
        [JsonProperty("angle_rad")] public double AngleRad;
        [JsonProperty("height_m")] public double HeightM;
    }
}

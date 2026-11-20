using Newtonsoft.Json;

namespace Spatium.Meta.Crafts
{
    /// <summary>A stage condition: <c>auto</c>, <c>surface</c> or <c>vacuum</c>, and a body id.</summary>
    public sealed class CraftConditionRecord
    {
        [JsonProperty("kind")] public string Kind = "auto";
        [JsonProperty("body")] public string Body = string.Empty;
    }
}

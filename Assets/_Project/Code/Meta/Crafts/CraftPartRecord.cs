using Newtonsoft.Json;

namespace Spatium.Meta.Crafts
{
    /// <summary>One part of a craft record.</summary>
    public sealed class CraftPartRecord
    {
        [JsonProperty("index")] public int Index;
        /// <summary>The part definition's stable id.</summary>
        [JsonProperty("part_def_id")] public string PartDefinitionId;
        /// <summary>The definition's dry mass when saved, kg (what a missing part's placeholder weighs).</summary>
        [JsonProperty("dry_mass_kg")] public double DryMass;
        [JsonProperty("parent_index")] public int ParentIndex = -1;
        [JsonProperty("parent_node_id")] public string ParentNodeId;
        [JsonProperty("own_node_id")] public string OwnNodeId;
        [JsonProperty("radial")] public CraftRadialRecord Radial = new CraftRadialRecord();
        [JsonProperty("roll_steps")] public int RollSteps;
        [JsonProperty("symmetry_group")] public int SymmetryGroup;
        [JsonProperty("tweakables")] public CraftTweakablesRecord Tweakables = new CraftTweakablesRecord();
    }
}

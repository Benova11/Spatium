using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>A craft file's Core form: part placements (a tree) and the stage list, first stage to fire first.</summary>
    public sealed class VehicleBlueprint
    {
        public VehicleBlueprint(string name, IReadOnlyList<PartPlacement> parts, IReadOnlyList<BlueprintStage> stages)
        {
            Name = name;
            Parts = parts;
            Stages = stages;
        }

        public string Name { get; }
        public IReadOnlyList<PartPlacement> Parts { get; }
        public IReadOnlyList<BlueprintStage> Stages { get; }
    }
}

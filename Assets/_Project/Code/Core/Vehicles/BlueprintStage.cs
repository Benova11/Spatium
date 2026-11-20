using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>One stage of a blueprint: the part instances one activation fires (engines, decouplers, clamps).</summary>
    public sealed class BlueprintStage
    {
        public BlueprintStage(IReadOnlyList<int> partInstanceIds)
        {
            PartInstanceIds = partInstanceIds;
        }

        public IReadOnlyList<int> PartInstanceIds { get; }
    }
}

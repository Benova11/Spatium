using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A craft file's Core form: part placements (a tree), the stage list (first stage to fire first) and the payload marker
    /// <see cref="AscentStageLimit"/>.
    /// </summary>
    public sealed class VehicleBlueprint
    {
        /// <summary><see cref="AscentStageLimit"/> of a vehicle whose every stage belongs to the ascent (no payload stages).</summary>
        public const int AllStages = int.MaxValue;

        /// <summary><see cref="AscentStageLimit"/> of a vehicle with no ascent stage left (a piece a break left with payload stages only).</summary>
        public const int NoAscentStages = -1;

        public VehicleBlueprint(string name, IReadOnlyList<PartPlacement> parts, IReadOnlyList<BlueprintStage> stages, int ascentStageLimit = AllStages)
        {
            Name = name;
            Parts = parts;
            Stages = stages;
            AscentStageLimit = ascentStageLimit < NoAscentStages ? NoAscentStages : ascentStageLimit;
        }

        public string Name { get; }
        public IReadOnlyList<PartPlacement> Parts { get; }
        public IReadOnlyList<BlueprintStage> Stages { get; }

        /// <summary>
        /// The payload marker (flight-dynamics brief §A): the index of the last activation a flight program may fire on its
        /// own; the stages after it are the payload's. <see cref="AllStages"/> when there is no payload stage;
        /// <see cref="NoAscentStages"/> when none is the ascent's. Asset and craft files spell "all" as −1; their mappers translate.
        /// </summary>
        public int AscentStageLimit { get; }
    }
}

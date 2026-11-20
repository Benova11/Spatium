using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Converts between the editing form and the immutable blueprint the factory builds from. Placements in the blueprint
    /// are derived (<see cref="IDesignGeometry"/>), never stored in the design.
    /// </summary>
    public interface IDesignBlueprintConverter
    {
        /// <summary>
        /// The vehicle part of <paramref name="design"/> (the root's tree; loose parts are left out) as a blueprint: instance
        /// ids kept, parents before children, derived placements, tweakables as <see cref="PartSettings"/>, the stage list
        /// with ids of parts not in the vehicle removed (a stage left empty is kept, so activation indices match the design's).
        /// </summary>
        VehicleBlueprint ToBlueprint(VehicleDesign design);

        /// <summary>
        /// A design from <paramref name="blueprint"/>: attachments from each placement's node ids, roll and radial offset
        /// recovered from its placement (the nearest roll step), tweakables from its settings, stages as given (auto-staging
        /// on when the auto rule reproduces them), no symmetry groups.
        /// </summary>
        VehicleDesign FromBlueprint(VehicleBlueprint blueprint);
    }
}

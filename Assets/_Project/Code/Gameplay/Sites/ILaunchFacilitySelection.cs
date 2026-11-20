using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// Which pad a vehicle launches from — the one rule, for stock vehicles and designs from the hall alike: the pad set whose
    /// mount seats the vehicle's base (<see cref="BaseDiameter"/>), i.e. the smallest mount at least that wide; a base wider
    /// than every mount takes the widest.
    /// </summary>
    public interface ILaunchFacilitySelection
    {
        /// <summary>The pad set <paramref name="vehicle"/> stands on.</summary>
        LaunchFacilityAsset For(VehicleBlueprint vehicle);

        /// <summary>
        /// The diameter of the vehicle's base, m: the bottom stack node of its lowest part that is not an engine (the part that
        /// rests on the mount's vehicle plane), or that part's bounding diameter if it has no such node.
        /// </summary>
        double BaseDiameter(VehicleBlueprint vehicle);
    }
}

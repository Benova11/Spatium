using Spatium.Core.Bodies;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>Where a blueprint stands on a launch pad (feed the result to <see cref="IVehicleFactory.Create"/>).</summary>
    public interface IPadPlacement
    {
        /// <summary>
        /// A <see cref="Situation.Prelaunch"/> placement at <paramref name="site"/> at <paramref name="time"/>: nose (+Z) up,
        /// +Y toward north, +X east (the local surface frame); the lowest point of any part's bounding cylinder on the pad
        /// surface (the site's altitude); co-rotating with the body.
        /// </summary>
        VehiclePlacement OnPad(VehicleBlueprint blueprint, ILaunchSite site, double time);
    }
}

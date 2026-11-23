using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Comms
{
    /// <summary>
    /// The link a vehicle has (M6 brief §3–§4): every deployed antenna to every ground station above its elevation mask with no body in the
    /// line of sight (spheres, no terrain), the antenna's field of regard about its mount normal on the vehicle's attitude; the best C/N₀
    /// sets the tier. No link with the bus dead; the umbilical on the pad.
    /// </summary>
    public interface ILinkModel
    {
        /// <summary>The link of <paramref name="vehicle"/> at <paramref name="position"/> (BCI of <paramref name="body"/>) at <paramref name="time"/>.</summary>
        LinkState Evaluate(VehicleState vehicle, BodyId body, Vector3d position, double time);
    }
}

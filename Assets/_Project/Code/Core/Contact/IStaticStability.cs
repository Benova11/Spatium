using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// The static tip-over check (brief §D read-out; RM §4.3): the support polygon of the deployed pads seen along an "up"
    /// direction, the centre of mass's distance from its nearest edge (the static margin, positive inside) and the CoM's
    /// height above the pads, so the tip angle is atan(margin/height). The model itself needs none of this — tip-over is
    /// emergent — it is what the HUD gauge and the touchdown report show.
    /// </summary>
    public interface IStaticStability
    {
        /// <summary>
        /// Margin and height for <paramref name="up"/> (unit, vehicle frame) with the pads deployed at <paramref name="time"/>;
        /// false when fewer than three pads are down (no support polygon).
        /// </summary>
        bool TryEvaluate(VehicleState vehicle, Vector3d up, double time, out double margin, out double height);

        /// <summary>
        /// The slope it tips on, the legs' compliance included (up = the vehicle's +Z; <see cref="StaticStability"/>: α + Δθ(α) =
        /// atan(margin/h)), rad; +∞ with fewer than three pads down.
        /// </summary>
        double TipLimit(VehicleState vehicle, double time);

        /// <summary>The rigid tip angle on level ground, atan(margin/h): the lean (from gravity) at which the CoM passes the support edge, rad; +∞ with fewer than three pads down.</summary>
        double RigidTipLimit(VehicleState vehicle, double time);
    }
}

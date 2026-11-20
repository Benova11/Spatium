using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// What the <c>MNV</c> hold points along (planning UX §4.2: "holds that vector"): the next node's remaining Δv direction,
    /// inertial (BCI axes are shared by every body's frame, so it holds in the vehicle's own reference frame).
    /// </summary>
    public interface IManoeuvreDirection
    {
        /// <summary>The unit direction for <paramref name="vehicle"/>; false when it has no node to fly.</summary>
        bool TryGetDirection(VehicleId vehicle, out Vector3d direction);
    }
}

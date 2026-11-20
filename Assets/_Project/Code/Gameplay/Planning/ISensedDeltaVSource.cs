using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// The hook for the burn's remaining Δv (planning UX §4.2, §12 <c>burn.dv_remaining_mps</c>): the velocity change a vehicle's
    /// own thrust has accumulated (brief §B: Δv_go = Δv_node − (SensedDeltaV − SensedDeltaV_start)). The session reads Core's
    /// <c>IVehicleReader.SensedDeltaV</c> (<see cref="VehicleSensedDeltaV"/>); <see cref="NullSensedDeltaVSource"/> reports none
    /// (the read model then shows the planned vector). Core's programs branch moves the baseline and remaining Δv into Core.
    /// </summary>
    public interface ISensedDeltaVSource
    {
        /// <summary>The vehicle's accumulated thrust Δv (inertial, m/s) since its creation; false when not sensed.</summary>
        bool TryGetSensedDeltaV(VehicleId vehicle, out Vector3d sensed);
    }
}

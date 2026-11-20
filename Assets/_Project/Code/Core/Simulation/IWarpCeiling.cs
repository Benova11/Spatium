using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// A rule that holds warp below physics warp for a vehicle (e.g. DESCENT's real time near the ground). <see cref="WarpLimits"/>
    /// asks it for the active vehicle after the rails rule.
    /// </summary>
    public interface IWarpCeiling
    {
        /// <summary>True, with the rate and its reason, when <paramref name="vehicle"/> may not run faster than <paramref name="maxRate"/> now.</summary>
        bool TryGetCeiling(VehicleState vehicle, out double maxRate, out WarpLimitReason reason);
    }
}

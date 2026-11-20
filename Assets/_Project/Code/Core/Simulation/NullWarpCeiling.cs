using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>No ceiling: only the rails rule limits warp.</summary>
    public sealed class NullWarpCeiling : IWarpCeiling
    {
        public bool TryGetCeiling(VehicleState vehicle, out double maxRate, out WarpLimitReason reason)
        {
            maxRate = double.PositiveInfinity;
            reason = WarpLimitReason.None;
            return false;
        }
    }
}

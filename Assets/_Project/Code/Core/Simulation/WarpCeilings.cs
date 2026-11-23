using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// Several <see cref="IWarpCeiling"/>s as one (DESCENT near the ground, appendages moving): the lowest ceiling wins, its reason shown; on a
    /// tie the first in the list (the order the scope writes out).
    /// </summary>
    public sealed class WarpCeilings : IWarpCeiling
    {
        readonly IReadOnlyList<IWarpCeiling> _ceilings;

        public WarpCeilings(IReadOnlyList<IWarpCeiling> ceilings)
        {
            _ceilings = ceilings;
        }

        public bool TryGetCeiling(VehicleState vehicle, out double maxRate, out WarpLimitReason reason)
        {
            maxRate = double.PositiveInfinity;
            reason = WarpLimitReason.None;
            bool any = false;
            for (int i = 0; i < _ceilings.Count; i++)
            {
                if (_ceilings[i].TryGetCeiling(vehicle, out double rate, out WarpLimitReason why) && rate < maxRate)
                {
                    maxRate = rate;
                    reason = why;
                    any = true;
                }
            }

            return any;
        }
    }
}

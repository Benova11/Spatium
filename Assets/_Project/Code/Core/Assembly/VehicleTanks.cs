using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>Tank helpers for the detached design-time vehicles the read-outs own.</summary>
    public static class VehicleTanks
    {
        /// <summary>Empties every tank of <paramref name="vehicle"/> (its mass cache invalidated) and returns it: its mass is then the dry mass.</summary>
        public static VehicleState Emptied(VehicleState vehicle)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                List<IPartModuleState> modules = vehicle.Parts[i].Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is TankModuleState tank)
                    {
                        tank.Amount = 0;
                    }
                }
            }

            vehicle.InvalidateMass();
            return vehicle;
        }
    }
}

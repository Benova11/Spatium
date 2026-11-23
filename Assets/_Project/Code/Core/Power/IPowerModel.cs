using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;

namespace Spatium.Core.Power
{
    /// <summary>
    /// The electrical model of a vehicle (M6 brief §1): the balance from its parts (batteries, wings on the Sun and the vehicle's attitude,
    /// the load table), the bank's rate of change E' = η_c·min(P_net, P_charge) or P_net/η_d, and the energy written back to every battery
    /// at the common state of charge. One home for the rule, the read-outs and the assembly analysis.
    /// </summary>
    public interface IPowerModel
    {
        /// <summary>The balance of <paramref name="vehicle"/> at <paramref name="time"/> under <paramref name="sun"/>.</summary>
        PowerBalance Balance(VehicleState vehicle, double time, in SunState sun);

        /// <summary>dE/dt of the bank, W (0 once full and charging).</summary>
        double EnergyRate(in PowerBalance balance);

        /// <summary>Sets every battery of <paramref name="vehicle"/> to <paramref name="energy"/> J shared at a common state of charge.</summary>
        void Store(VehicleState vehicle, double energy);
    }
}

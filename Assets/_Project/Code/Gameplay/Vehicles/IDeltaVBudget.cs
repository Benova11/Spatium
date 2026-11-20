using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// A vehicle's whole remaining Δv (rules §9: one home per derived figure). Engine-side until Core's
    /// <see cref="IStageStack"/> carries a total of its own; every consumer asks here and never sums the stages itself.
    /// </summary>
    public interface IDeltaVBudget
    {
        /// <summary>The sum of the vehicle's remaining propulsive stages' vacuum Δv, m/s; 0 when none is left.</summary>
        double Total(VehicleId vehicle);
    }
}

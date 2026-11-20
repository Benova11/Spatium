using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// <see cref="IDeltaVBudget"/> over <see cref="IStageStack"/>: the stages' Δv summed, leaving out a stage whose Δv is
    /// unbounded (nothing left to push). Allocation-free.
    /// </summary>
    public sealed class StageDeltaVBudget : IDeltaVBudget
    {
        readonly IStageStack _stages;

        public StageDeltaVBudget(IStageStack stages)
        {
            _stages = stages;
        }

        public double Total(VehicleId vehicle) => _stages.TotalDeltaV(vehicle);
    }
}

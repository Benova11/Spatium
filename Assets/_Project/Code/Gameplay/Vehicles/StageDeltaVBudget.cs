using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// <see cref="IDeltaVBudget"/> over <see cref="IStageStack"/>: the stages' Δv summed, leaving out a stage whose Δv is
    /// unbounded (nothing left to push). Allocation-free.
    /// </summary>
    public sealed class StageDeltaVBudget : IDeltaVBudget
    {
        const int MaxStages = 16;

        readonly IStageStack _stages;
        readonly StageSummary[] _buffer = new StageSummary[MaxStages];

        public StageDeltaVBudget(IStageStack stages)
        {
            _stages = stages;
        }

        public double Total(VehicleId vehicle)
        {
            int count = _stages.Compute(vehicle, _buffer);
            double total = 0;
            for (int i = 0; i < count; i++)
            {
                if (!double.IsInfinity(_buffer[i].DeltaV))
                {
                    total += _buffer[i].DeltaV;
                }
            }

            return total;
        }
    }
}

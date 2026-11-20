using Spatium.Core.Vehicles;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>Test double: every vehicle has the same given stages (only the per-vehicle figures are answered).</summary>
    public sealed class FixedStageStack : IStageStack
    {
        readonly StageSummary[] _stages;

        public FixedStageStack(params StageSummary[] stages)
        {
            _stages = stages;
        }

        public int Compute(VehicleId vehicle, StageSummary[] into)
        {
            int count = System.Math.Min(_stages.Length, into.Length);
            System.Array.Copy(_stages, into, count);
            return count;
        }

        public double TotalDeltaV(VehicleId vehicle)
        {
            double sum = 0;
            foreach (StageSummary stage in _stages)
            {
                sum += stage.CanFire ? stage.DeltaV : 0;
            }

            return sum;
        }

        public int ActivationOf(VehicleId vehicle, int partInstanceId) => -1;

        public StageActivation Next(VehicleId vehicle) => new StageActivation(-1, false, false, false);

        public int Compute(VehicleState vehicle, IStageAmbient ambient, StageSummary[] into) => Compute(vehicle.Id, into);

        public void DrainThrough(VehicleState vehicle, int lastActivation)
        {
        }

        public void DropActivations(VehicleState vehicle, int[] into)
        {
            for (int i = 0; i < into.Length; i++)
            {
                into[i] = int.MaxValue;
            }
        }
    }
}

using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IStageBurnouts"/>: the stage stack's own burn (<see cref="IStageStack.DrainThrough"/>) on a
    /// fresh state, then the parts dropped by the activations up to the stage taken away — so the burnout's mass is the
    /// stack's <see cref="StageSummary.MassAtBurnout"/>, not a second burn rule.
    /// </summary>
    public sealed class StageBurnouts : IStageBurnouts
    {
        readonly IDesignVehicleBuilder _builder;
        readonly IStageStack _stack;

        int[] _drops = new int[16];

        public StageBurnouts(IDesignVehicleBuilder builder, IStageStack stack)
        {
            _builder = builder;
            _stack = stack;
        }

        public VehicleState AtBurnout(DesignVehicle vehicle, int stageIndex)
        {
            VehicleState state = _builder.Instantiate(vehicle);
            int n = state.Parts.Count;
            if (_drops.Length < n)
            {
                _drops = new int[System.Math.Max(n, _drops.Length * 2)];
            }

            _stack.DropActivations(state, _drops);
            _stack.DrainThrough(state, stageIndex);

            var remaining = new VehicleState { Name = state.Name, Situation = Situation.Flying, Stages = state.Stages };
            for (int i = 0; i < n; i++)
            {
                if (_drops[i] > stageIndex)
                {
                    remaining.Parts.Add(state.Parts[i]);
                }
            }

            return remaining;
        }
    }
}

using Spatium.Core.Simulation;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Which activation drops a part (the stage stack's drop rule, one home): the UI names a part that is in no activation list — an RCS host's
    /// tank — by the propulsive stage it leaves with (UX living-vehicle §2.3 <c>S11 RETURN 312 kg</c>).
    /// </summary>
    public interface IPartStageReadouts
    {
        /// <summary>The activation that drops <paramref name="partInstanceId"/> from <paramref name="vehicle"/>; <see cref="int.MaxValue"/> never; −1 unknown.</summary>
        int DropActivation(VehicleId vehicle, int partInstanceId);
    }

    /// <summary>The reference <see cref="IPartStageReadouts"/> over <see cref="IStageStack.DropActivations"/>.</summary>
    public sealed class PartStageReadouts : IPartStageReadouts
    {
        readonly UniverseState _universe;
        readonly IStageStack _stages;
        int[] _drops = new int[64];

        public PartStageReadouts(UniverseState universe, IStageStack stages)
        {
            _universe = universe;
            _stages = stages;
        }

        public int DropActivation(VehicleId id, int partInstanceId)
        {
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle))
            {
                return -1;
            }

            int index = vehicle.IndexOfPart(partInstanceId);
            if (index < 0)
            {
                return -1;
            }

            if (_drops.Length < vehicle.Parts.Count)
            {
                _drops = new int[vehicle.Parts.Count * 2];
            }

            _stages.DropActivations(vehicle, _drops);
            return _drops[index];
        }
    }
}

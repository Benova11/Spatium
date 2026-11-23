using Spatium.Core.Simulation;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The stage a part of a flying vehicle flies with, by id (the flight HUD's side of <see cref="IPartStages"/>, the one rule the hall uses too):
    /// an RCS host's tank is in no activation list, so the UI names it by its section's engine stage (UX living-vehicle §2.3 <c>S11 RETURN 312 kg</c>).
    /// </summary>
    public interface IPartStageReadouts
    {
        /// <summary>The stage of <paramref name="partInstanceId"/> on <paramref name="vehicle"/>; (−1, false) for an unknown vehicle or part.</summary>
        PartStage Of(VehicleId vehicle, int partInstanceId);
    }

    /// <summary>The reference <see cref="IPartStageReadouts"/> over <see cref="IPartStages"/>.</summary>
    public sealed class PartStageReadouts : IPartStageReadouts
    {
        readonly UniverseState _universe;
        readonly IPartStages _stages;

        public PartStageReadouts(UniverseState universe, IPartStages stages)
        {
            _universe = universe;
            _stages = stages;
        }

        public PartStage Of(VehicleId id, int partInstanceId) =>
            _universe.TryGetVehicle(id, out VehicleState vehicle) ? _stages.Of(vehicle, partInstanceId) : new PartStage(-1, false);
    }
}

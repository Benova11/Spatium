using Spatium.Core.Simulation;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The reference <see cref="IPartLoss"/>: breaks each child connection of the part, then its own connection to its parent (each a
    /// <see cref="ISeparationService.Break"/>, which decides by command-module priority which piece keeps the id), and destroys the
    /// piece left holding the part alone — <see cref="Situation.Destroyed"/>, its forces cleared, <see cref="VehicleDestroyed"/> with
    /// the cause and <see cref="SituationChanged"/>. A vehicle of that part alone is destroyed directly. Allocates only on a loss.
    /// </summary>
    public sealed class PartLoss : IPartLoss
    {
        readonly ISeparationService _separation;
        readonly ISimulationEventSink _events;

        public PartLoss(ISeparationService separation, ISimulationEventSink events)
        {
            _separation = separation;
            _events = events;
        }

        public void Destroy(UniverseState universe, VehicleState vehicle, int partInstanceId, DestructionCause cause, double time, double shieldAngle = double.NaN)
        {
            VehicleState owner = vehicle;
            int index = owner.IndexOfPart(partInstanceId);
            if (index < 0)
            {
                return;
            }

            var children = new System.Collections.Generic.List<int>();
            for (int i = 0; i < owner.Parts.Count; i++)
            {
                if (owner.Parts[i].ParentInstanceId == partInstanceId)
                {
                    children.Add(owner.Parts[i].InstanceId);
                }
            }

            for (int c = 0; c < children.Count; c++)
            {
                owner = Holder(owner, _separation.Break(universe, owner, children[c]), partInstanceId);
            }

            index = owner.IndexOfPart(partInstanceId);
            if (owner.Parts[index].ParentInstanceId >= 0 && owner.Parts.Count > 1)
            {
                owner = Holder(owner, _separation.Break(universe, owner, partInstanceId), partInstanceId);
            }

            Situation from = owner.Situation;
            owner.Situation = Situation.Destroyed;
            owner.Forces.Clear();
            _events.Publish(new VehicleDestroyed(time, owner.Id, cause, 0, shieldAngle));
            _events.Publish(new SituationChanged(time, owner.Id, from, Situation.Destroyed));
        }

        /// <summary>Which of the two pieces of a break holds the part.</summary>
        static VehicleState Holder(VehicleState kept, VehicleState split, int partInstanceId) =>
            kept.IndexOfPart(partInstanceId) >= 0 ? kept : split;
    }
}

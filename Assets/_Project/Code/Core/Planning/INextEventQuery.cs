using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// "Warp to next event" (UX §3.6, §5.1; key <c>;</c>): the earliest of the vehicle's next node ignition (t_n − t½), its
    /// next reference change, next periapsis and impact, on the path through its plan, each with its safe lead
    /// (<see cref="NextEvent.ArrivalTime"/>, clamped to now inside the lead). Events already past are skipped. Keeps its own cached
    /// prediction, so asking every frame is cheap while the path is unchanged.
    /// </summary>
    public interface INextEventQuery
    {
        /// <summary>The next event of <paramref name="vehicle"/> after now; false when none lies within the prediction.</summary>
        bool TryGetNext(VehicleId vehicle, out NextEvent next);
    }
}

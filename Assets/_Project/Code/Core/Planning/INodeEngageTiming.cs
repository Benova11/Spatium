using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The one home of a node's engage-by (UX return-and-entry §4): the turn time from <c>Flight.IAttitudeAuthority.OrientTime</c> onto the node's
    /// burn vector, the ignition from <see cref="INodeBurnTiming"/>, and engage-by = ignition − turn − EXEC's engage margin. EXEC refuses
    /// after it; "warp to next event" arrives at it while EXEC is not engaged; the node panel and burn block show it.
    /// </summary>
    public interface INodeEngageTiming
    {
        /// <summary>Node <paramref name="nodeIndex"/> of <paramref name="vehicle"/>'s plan; <see cref="NodeEngage.Unknown"/> when it cannot be judged.</summary>
        NodeEngage Engage(VehicleId vehicle, int nodeIndex);
    }
}

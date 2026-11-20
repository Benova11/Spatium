using Spatium.Core.Planning;

namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// "Warp to next event" (planning UX §3.6, §5.1; key <c>;</c>): warps at the highest allowed rung and steps down so the
    /// clock arrives at ×1 at the event's safe arrival time (Core's <see cref="NextEvent.ArrivalTime"/>), never past it.
    /// Any other warp request cancels it.
    /// </summary>
    public interface IWarpToEvent
    {
        /// <summary>Starts warping to the active vehicle's next event; false when there is none.</summary>
        bool Engage();

        /// <summary>Stops (warp stays where it is).</summary>
        void Cancel();

        /// <summary>True while warping to an event.</summary>
        bool IsActive { get; }

        /// <summary>The event warped to (valid while <see cref="IsActive"/>).</summary>
        NextEvent Target { get; }
    }
}

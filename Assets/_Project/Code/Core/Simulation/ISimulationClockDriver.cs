namespace Spatium.Core.Simulation
{
    /// <summary>The coordinator's side of the clock: it reads the request and sets the rate that takes effect.</summary>
    public interface ISimulationClockDriver : ISimulationClock
    {
        /// <summary>The last rate requested by the player.</summary>
        double RequestedWarpRate { get; }

        /// <summary>Sets the rate in effect (the request after the coordinator's caps).</summary>
        void SetEffectiveWarpRate(double rate);

        /// <summary>
        /// Replaces the player's request (clamped like a request): the coordinator's auto-drop to ×1 when the active vehicle
        /// reaches a boundary at warp.
        /// </summary>
        void OverrideRequestedWarpRate(double rate);
    }
}

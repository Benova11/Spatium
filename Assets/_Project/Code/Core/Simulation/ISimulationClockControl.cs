namespace Spatium.Core.Simulation
{
    /// <summary>The player's handle on time: request a warp rate. The coordinator decides what rate takes effect.</summary>
    public interface ISimulationClockControl : ISimulationClock
    {
        /// <summary>The last rate requested (clamped to [0, max warp]).</summary>
        double RequestedWarpRate { get; }

        /// <summary>Requests a warp rate; 0 pauses. Clamped to [0, <see cref="SimulationSettings.MaxWarpRate"/>].</summary>
        void RequestWarpRate(double rate);
    }
}

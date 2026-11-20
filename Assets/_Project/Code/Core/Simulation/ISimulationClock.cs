namespace Spatium.Core.Simulation
{
    /// <summary>Simulation time (seconds since J2000) and the warp rate in effect. Read-only.</summary>
    public interface ISimulationClock
    {
        /// <summary>Simulation time, s since J2000 (TT).</summary>
        double Time { get; }

        /// <summary>The warp rate in effect (the requested rate after the physics-warp cap).</summary>
        double WarpRate { get; }
    }
}

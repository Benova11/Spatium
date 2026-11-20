namespace Spatium.Core.Simulation
{
    /// <summary>What happened to an engine.</summary>
    public enum EngineEvent
    {
        Ignited,
        Shutdown,
        FlamedOut,

        /// <summary>A throttle-up asked a shut-down engine to relight and it has no restarts left: it stays off.</summary>
        RestartUnavailable,
    }
}

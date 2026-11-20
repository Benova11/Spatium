namespace Spatium.Services.Time
{
    /// <summary>Frame time (not simulation time — that is ISimulationClock, rules Sec.11.2), wrapped so nothing outside Services reads <c>UnityEngine.Time</c>.</summary>
    public interface ITimeProvider
    {
        float DeltaTime { get; }

        float UnscaledDeltaTime { get; }

        /// <summary>Wall-clock seconds. Diagnostics and UI only — never an input to the simulation (rules Sec.11.5).</summary>
        double RealtimeSinceStartup { get; }

        /// <summary>The number of the current frame (to sample per-frame state once a frame).</summary>
        int FrameCount { get; }
    }
}

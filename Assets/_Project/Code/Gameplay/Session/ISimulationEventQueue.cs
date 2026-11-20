namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// The engine side of the simulation's event sink: events raised during a step are held, not published, so no
    /// subscriber ever runs inside a simulation phase. <see cref="SandboxLoop"/> flushes them once per frame, right after
    /// the simulation has advanced and before the presenters run.
    /// </summary>
    public interface ISimulationEventQueue
    {
        /// <summary>Publishes every held event to its channel, in the order the simulation raised them, and empties the queue.</summary>
        void Flush();
    }
}

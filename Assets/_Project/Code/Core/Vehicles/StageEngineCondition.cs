namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A stage's engines as a whole, best first: what the stage can still do (<see cref="StageSummary.Condition"/>). The
    /// stage takes the condition of its most capable engine.
    /// </summary>
    public enum StageEngineCondition
    {
        /// <summary>Not lit yet (a later activation lights it).</summary>
        Ready,

        /// <summary>Lit now (running, possibly at zero throttle).</summary>
        Running,

        /// <summary>Lit before and shut down with a restart left: a throttle-up relights it. Counted as relit at full throttle.</summary>
        ShutDown,

        /// <summary>Shut down with no restart left: contributes nothing.</summary>
        OutOfRestarts,

        /// <summary>Ran out of a propellant: contributes nothing.</summary>
        FlamedOut,
    }
}

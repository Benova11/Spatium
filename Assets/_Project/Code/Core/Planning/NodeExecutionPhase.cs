namespace Spatium.Core.Planning
{
    /// <summary>What the execution program reports about one node (the hook for UX §3.5 BURNING / DONE).</summary>
    public enum NodeExecutionPhase
    {
        /// <summary>Not being executed.</summary>
        None = 0,

        /// <summary>The engine is firing for it.</summary>
        Burning = 1,

        /// <summary>Executed (residual below the done threshold, throttle 0).</summary>
        Done = 2,
    }
}

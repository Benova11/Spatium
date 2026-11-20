namespace Spatium.Core.Planning
{
    /// <summary>
    /// A node's state (UX §3.5). Core derives <see cref="Planned"/>, <see cref="Next"/>, <see cref="Imminent"/>,
    /// <see cref="Missed"/> and <see cref="Invalid"/>; <see cref="Burning"/> and <see cref="Done"/> come from the execution
    /// program through <see cref="INodeExecutionStatus"/> (the hook; a Null Object until EXEC lands).
    /// </summary>
    public enum ManoeuvreNodeState
    {
        /// <summary>In the future, not the next one.</summary>
        Planned = 0,

        /// <summary>The earliest future node.</summary>
        Next = 1,

        /// <summary>The next node, within its ignition lead + <see cref="PlanningSettings.ImminentWindow"/>.</summary>
        Imminent = 2,

        /// <summary>Its time has passed without a burn (kept until dragged later or deleted).</summary>
        Missed = 3,

        /// <summary>An earlier edit ends the path before it (impact, patch limit, horizon); never silently deleted.</summary>
        Invalid = 4,

        /// <summary>The execution program is burning it (from <see cref="INodeExecutionStatus"/>).</summary>
        Burning = 5,

        /// <summary>The execution program finished it (from <see cref="INodeExecutionStatus"/>).</summary>
        Done = 6,
    }
}

namespace Spatium.Core.Planning
{
    /// <summary>The one home of the questions asked about a node's <see cref="ManoeuvreNodeState"/> (S4 review nit: the map had three copies).</summary>
    public static class ManoeuvreNodeStates
    {
        /// <summary>The node is the one to fly: the next one, imminent, or being burnt (UX §3.5; not PLANNED, MISSED, INVALID or DONE).</summary>
        public static bool IsUpcoming(ManoeuvreNodeState state) =>
            state == ManoeuvreNodeState.Next || state == ManoeuvreNodeState.Imminent || state == ManoeuvreNodeState.Burning;
    }
}

namespace Spatium.Core.Planning
{
    /// <summary>The one home of the questions asked about a node's <see cref="ManoeuvreNodeState"/> (S4 review nit: the map had three copies).</summary>
    public static class ManoeuvreNodeStates
    {
        /// <summary>True for a node still ahead or being flown: PLANNED, NEXT, IMMINENT or BURNING (not MISSED, INVALID or DONE).</summary>
        public static bool IsUpcoming(ManoeuvreNodeState state) =>
            state == ManoeuvreNodeState.Planned || state == ManoeuvreNodeState.Next || state == ManoeuvreNodeState.Imminent
            || state == ManoeuvreNodeState.Burning;
    }
}

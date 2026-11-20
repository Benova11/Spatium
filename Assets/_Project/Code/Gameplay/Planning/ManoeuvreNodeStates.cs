using Spatium.Core.Planning;

namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// Questions about a <see cref="ManoeuvreNodeState"/>, asked in one place. Engine-side stand-in with the exact name and shape
    /// of Core's (the programs branch adds <c>Spatium.Core.Planning.ManoeuvreNodeStates</c>): when that lands, this file is
    /// deleted and its callers read Core's.
    /// </summary>
    public static class ManoeuvreNodeStates
    {
        /// <summary>The node is the one to fly: the next one, imminent, or being burnt (UX §3.5).</summary>
        public static bool IsUpcoming(ManoeuvreNodeState state) =>
            state == ManoeuvreNodeState.Next || state == ManoeuvreNodeState.Imminent || state == ManoeuvreNodeState.Burning;
    }
}

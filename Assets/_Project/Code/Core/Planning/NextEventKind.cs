namespace Spatium.Core.Planning
{
    /// <summary>The kinds of event "warp to next event" (UX §3.6, key <c>;</c>) stops at.</summary>
    public enum NextEventKind
    {
        /// <summary>Nothing ahead.</summary>
        None = 0,

        /// <summary>The next node's ignition (node time − ignition lead).</summary>
        NodeIgnition = 1,

        /// <summary>A reference-body change (SOI entry or exit).</summary>
        ReferenceChange = 2,

        /// <summary>The next periapsis.</summary>
        Periapsis = 3,

        /// <summary>Impact on the terrain.</summary>
        Impact = 4,

        /// <summary>The next node's engage-by while EXEC is not engaged (UX return-and-entry §4): arrive in time to engage it.</summary>
        EngageBy = 5,

        /// <summary>On the pad with a body targeted: the next launch window toward it (UX return-and-entry §5.3, <c>[Warp to window ;]</c>).</summary>
        LaunchWindow = 6,
    }
}

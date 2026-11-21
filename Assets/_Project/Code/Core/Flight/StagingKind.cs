namespace Spatium.Core.Flight
{
    /// <summary>What the next stage request does (UX return-and-entry §3 rule 1, §17 <c>staging.next.kind</c>).</summary>
    public enum StagingKind
    {
        /// <summary>No activation left.</summary>
        None = 0,

        /// <summary>Lights engines (nothing to drop).</summary>
        Ignite = 1,

        /// <summary>Drops a stage; nothing lights with it (throttle 0, or nothing to light after it).</summary>
        Separate = 2,

        /// <summary>Drops a shell (a fairing) or the last propulsive stage: nothing lights after it.</summary>
        Jettison = 3,

        /// <summary>Releases the launch clamps.</summary>
        Release = 4,

        /// <summary>A staging pair: a spent stage dropped and the next one lit, by one request (thrust commanded).</summary>
        Pair = 5,

        /// <summary>The staging pair on the surface: the descent stage left on the ground, the return stage lit.</summary>
        LiftOff = 6,

        /// <summary>An activation that does none of these (an empty one).</summary>
        Activate = 7,
    }
}

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The kinds of pilot input the take-over rule distinguishes (UX §4.3 "Interrupting EXEC", §7.5 "Take-over"): what the
    /// engine side found in a frame, asked of <see cref="IProgramTakeoverRules"/> one by one. Warp, camera, map and node keys
    /// are not flight input and never reach the rule.
    /// </summary>
    public enum PilotInputKind
    {
        /// <summary>Pitch, yaw or roll.</summary>
        Rotation = 0,

        /// <summary>The throttle up/down keys (rate).</summary>
        ThrottleRate = 1,

        /// <summary>Z: full throttle.</summary>
        ThrottleFull = 2,

        /// <summary>X: cut the engine.</summary>
        ThrottleCut = 3,

        /// <summary>Space: stage.</summary>
        Stage = 4,

        /// <summary>A hold key (Alt+digit) or the stability toggle.</summary>
        Hold = 5,

        /// <summary>G: the program key.</summary>
        ProgramKey = 6,
    }
}

namespace Spatium.Core.Flight
{
    /// <summary>What a pilot input does to a running program (<see cref="IProgramTakeoverRules"/>).</summary>
    public enum TakeoverResponse
    {
        /// <summary>The program disengages in the same frame and the input then acts as the pilot's (UX §4.3).</summary>
        Disengage = 0,

        /// <summary>
        /// The input goes to the program and it keeps flying: SPACE in EXEC's STAGE (the stage it waits for), the throttle keys
        /// in DESCENT's TERMINAL (descent-rate trim, Apollo P66).
        /// </summary>
        PassToProgram = 1,
    }
}

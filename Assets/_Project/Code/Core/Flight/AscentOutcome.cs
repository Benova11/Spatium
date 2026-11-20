namespace Spatium.Core.Flight
{
    /// <summary>
    /// Why the ascent program let go of its vehicle (<see cref="ControlInput.AscentOutcome"/>), decided by
    /// <see cref="GuidancePhase"/> when it disengages the program itself.
    /// </summary>
    public enum AscentOutcome
    {
        /// <summary>The program is engaged, was never engaged, or the pilot disengaged it.</summary>
        None = 0,

        /// <summary>The program finished: orbit reached, engines stopped (<see cref="IAscentGuidance.IsComplete"/>).</summary>
        Completed = 1,

        /// <summary>The vehicle broke up under it (a structural break changed its part set): it will not fly what is left.</summary>
        BrokenUp = 2,
    }
}

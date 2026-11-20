namespace Spatium.Core.Simulation
{
    /// <summary>The next analytic jump the rails policy allows: how long, and whether its end is a boundary that drops warp to ×1.</summary>
    public readonly struct RailsJump
    {
        public RailsJump(double duration, bool dropsWarp)
        {
            Duration = duration;
            DropsWarp = dropsWarp;
        }

        /// <summary>The jump, s (at most the time asked for).</summary>
        public double Duration { get; }

        /// <summary>
        /// True when the jump ends at a boundary of the active vehicle (reference change, atmosphere or terrain floor) or at a
        /// scheduled event: reaching it resets the requested warp to ×1.
        /// </summary>
        public bool DropsWarp { get; }
    }
}

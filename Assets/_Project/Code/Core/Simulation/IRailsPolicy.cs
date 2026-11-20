namespace Spatium.Core.Simulation
{
    /// <summary>
    /// Decides whether the whole universe may be advanced on rails (rules §11.3) and does the jump. When
    /// <see cref="AllOnRails"/> holds, the coordinator skips the fixed-step phases and advances the frame's whole warped
    /// time in jumps of the policy's choosing (split at reference changes and scheduled events). Otherwise the warp is
    /// capped to physics warp and the phases run at the fixed step.
    /// </summary>
    public interface IRailsPolicy
    {
        /// <summary>True when every vehicle may be advanced analytically this frame.</summary>
        bool AllOnRails(UniverseState universe);

        /// <summary>The largest jump, s, from now that does not cross an event, at most <paramref name="remaining"/>.</summary>
        double NextJump(UniverseState universe, double remaining);

        /// <summary>Advances every vehicle on rails over the context's step. The coordinator then moves the time.</summary>
        void Jump(UniverseState universe, in StepContext context);
    }
}

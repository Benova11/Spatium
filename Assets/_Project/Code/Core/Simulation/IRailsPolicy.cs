namespace Spatium.Core.Simulation
{
    /// <summary>
    /// Decides whether the whole universe may be advanced on rails (rules §11.3) and does the jump. When
    /// <see cref="AllOnRails"/> holds and the warp is above physics warp, the coordinator skips the fixed-step phases and
    /// advances the frame's whole warped time in jumps of the policy's choosing (split at reference changes, floor
    /// entries and scheduled events). Otherwise the phases run at the fixed step.
    /// </summary>
    public interface IRailsPolicy
    {
        /// <summary>True when every vehicle may be advanced analytically now.</summary>
        bool AllOnRails(UniverseState universe);

        /// <summary>The largest jump from now, at most <paramref name="remaining"/>, that does not cross a boundary.</summary>
        RailsJump NextJump(UniverseState universe, double remaining);

        /// <summary>Advances every vehicle on rails over the context's step. The coordinator then moves the time.</summary>
        void Jump(UniverseState universe, in StepContext context);
    }
}

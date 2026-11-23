namespace Spatium.Core.Simulation
{
    /// <summary>
    /// What a rails jump owes beyond the coast (M6 brief Finding 1): the times it must stop at — the scheduled events (manoeuvre ignitions,
    /// DESCENT's phases) and the active vehicle's system consequences and their leads — and the vehicle systems advanced over its span,
    /// exactly as the fixed-step phase advances them.
    /// </summary>
    public interface IRailsEvents
    {
        /// <summary>The first stop after now within <paramref name="horizon"/> s; false when none.</summary>
        bool TryGetNextStop(UniverseState universe, double horizon, out double time);

        /// <summary>Advances every vehicle's systems over the jump (before the vehicles move: the path starts at their state now).</summary>
        void Advance(UniverseState universe, in StepContext context);
    }
}

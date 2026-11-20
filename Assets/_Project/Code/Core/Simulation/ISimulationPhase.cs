namespace Spatium.Core.Simulation
{
    /// <summary>
    /// One pure stage of a fixed step (control, propulsion, gravity, integration, …). Phases run in the order the
    /// composition root writes out; they read and write <see cref="UniverseState"/> and nothing else.
    /// </summary>
    public interface ISimulationPhase
    {
        /// <summary>The largest step, s, this phase is valid for; <see cref="double.PositiveInfinity"/> for no limit.</summary>
        double MaxStep { get; }

        /// <summary>Advances this phase's part of the state over <paramref name="context"/>'s step.</summary>
        void Step(UniverseState universe, in StepContext context);
    }
}

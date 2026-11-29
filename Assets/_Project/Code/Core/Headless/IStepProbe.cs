using Spatium.Core.Simulation;

namespace Spatium.Core.Headless
{
    /// <summary>
    /// A look-only hook into a headless world's step (<see cref="HeadlessWorld"/>): called once per fixed step right before
    /// Integration, when the step's forces (thrust, aerodynamics, gravity) are all in the accumulators and the structure's loads
    /// are computed, so a recorder can integrate what the integrator integrates, however frames slice the steps. It must not
    /// change the state (the game's step has no such slot: <see cref="StepProbePhase"/> is the headless order's one extra phase).
    /// </summary>
    public interface IStepProbe
    {
        void Observe(UniverseState universe, in StepContext context);
    }

    /// <summary>The probe that looks at nothing (a headless world nobody records).</summary>
    public sealed class NullStepProbe : IStepProbe
    {
        public static readonly NullStepProbe Instance = new NullStepProbe();

        public void Observe(UniverseState universe, in StepContext context)
        {
        }
    }

    /// <summary>The phase that runs a <see cref="IStepProbe"/> (no step-size limit, no state change).</summary>
    public sealed class StepProbePhase : ISimulationPhase
    {
        readonly IStepProbe _probe;

        public StepProbePhase(IStepProbe probe)
        {
            _probe = probe;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context) => _probe.Observe(universe, in context);
    }
}

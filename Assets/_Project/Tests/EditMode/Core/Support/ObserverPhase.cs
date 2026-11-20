using System;
using Spatium.Core.Simulation;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// Test instrumentation: a phase that only looks. <see cref="TestSimulation"/> runs it right before Integration, when
    /// the step's forces (thrust, aerodynamics, gravity) are all in the accumulators, so a harness can integrate what the
    /// integrator integrates, step by step, however frames slice the steps.
    /// </summary>
    public sealed class ObserverPhase : ISimulationPhase
    {
        /// <summary>Called once per step with the universe and the step; no-op by default.</summary>
        public Action<UniverseState, StepContext> OnStep { get; set; } = (_, __) => { };

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context) => OnStep(universe, context);
    }
}

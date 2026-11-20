using Spatium.Core.Planning;

namespace Spatium.Gameplay.Planning
{
    /// <summary>The Core services the planning read model computes node rows with, as one dependency (rules §1 facade).</summary>
    public sealed class PlanningBurnServices
    {
        public PlanningBurnServices(INodeBurnCalculator burns, INodeStateClassifier states, ITargetReadoutCalculator targets,
            INodeExecutionStatus execution, ISensedDeltaVSource sensed)
        {
            Burns = burns;
            States = states;
            Targets = targets;
            Execution = execution;
            Sensed = sensed;
        }

        public INodeBurnCalculator Burns { get; }
        public INodeStateClassifier States { get; }
        public ITargetReadoutCalculator Targets { get; }

        /// <summary>The execution program's hook (BURNING / DONE); a Null Object until EXEC lands.</summary>
        public INodeExecutionStatus Execution { get; }

        /// <summary>Sensed thrust Δv; a Null Object until Core's <c>SensedDeltaV</c> lands.</summary>
        public ISensedDeltaVSource Sensed { get; }
    }
}

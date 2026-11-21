using Spatium.Core.Planning;

namespace Spatium.Gameplay.Planning
{
    /// <summary>The Core services the planning read model computes node rows with, as one dependency (rules §1 facade).</summary>
    public sealed class PlanningBurnServices
    {
        public PlanningBurnServices(INodeBurnCalculator burns, INodeStateClassifier states, ITargetReadoutCalculator targets,
            INodeExecutionStatus execution)
        {
            Burns = burns;
            States = states;
            Targets = targets;
            Execution = execution;
        }

        public INodeBurnCalculator Burns { get; }
        public INodeStateClassifier States { get; }
        public ITargetReadoutCalculator Targets { get; }

        /// <summary>The execution program's hook (BURNING / DONE); a Null Object until EXEC lands.</summary>
        public INodeExecutionStatus Execution { get; }
    }
}

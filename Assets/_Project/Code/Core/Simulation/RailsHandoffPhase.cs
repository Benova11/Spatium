namespace Spatium.Core.Simulation
{
    /// <summary>
    /// Runs right after Control: puts each free vehicle in the regime the handoff allows for this step (a coasting vehicle
    /// the pilot just throttled up comes off rails before propulsion; one that cut its engines goes on rails).
    /// </summary>
    public sealed class RailsHandoffPhase : ISimulationPhase
    {
        readonly IRailsHandoff _handoff;

        public RailsHandoffPhase(IRailsHandoff handoff)
        {
            _handoff = handoff;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            _handoff.Update(universe, context.Time);
        }
    }
}

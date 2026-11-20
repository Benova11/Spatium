using System;
using System.Collections.Generic;
using Spatium.Core.Simulation;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// The simulation step's phases in order (rules §11.2), written out in the sandbox scope and handed to the
    /// coordinator. A named type rather than a raw <c>IReadOnlyList&lt;ISimulationPhase&gt;</c>, so it can never collide
    /// with the container's collection resolution.
    /// </summary>
    public sealed class SimulationPhaseOrder
    {
        readonly ISimulationPhase[] _phases;

        public SimulationPhaseOrder(params ISimulationPhase[] phases)
        {
            _phases = phases ?? throw new ArgumentNullException(nameof(phases));
        }

        /// <summary>The phases, first to last.</summary>
        public IReadOnlyList<ISimulationPhase> Phases => _phases;
    }
}

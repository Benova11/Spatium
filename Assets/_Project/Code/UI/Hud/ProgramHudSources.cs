using Spatium.Core.Flight;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Planning;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// What the PROGRAM block reads of the flight computer (rules §1: one facade for related dependencies): Core's programs, their
    /// phases and availability, the universe for the active vehicle, and the take-over note. Immutable.
    /// </summary>
    public sealed class ProgramHudSources
    {
        public ProgramHudSources(IFlightComputer computer, IUniverseReader universe, ITakeoverNotes takeover, IPlanningReadModel planning,
            Spatium.Gameplay.Map.IViewMode viewMode)
        {
            ViewMode = viewMode;
            Planning = planning;
            Computer = computer;
            Universe = universe;
            Takeover = takeover;
        }

        public IFlightComputer Computer { get; }
        public IUniverseReader Universe { get; }
        public ITakeoverNotes Takeover { get; }

        /// <summary>The planning read model: the BURN block's burn read-out (the BURNING line quotes its time left).</summary>
        public IPlanningReadModel Planning { get; }

        /// <summary>Whether the map is open (with a node selected, the node panel shows).</summary>
        public Spatium.Gameplay.Map.IViewMode ViewMode { get; }
    }
}

using Spatium.Core.Flight;
using Spatium.Core.Simulation;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// What the PROGRAM block reads of the flight computer (rules §1: one facade for related dependencies): Core's programs, their
    /// phases and availability, the universe for the active vehicle, and the take-over note. Immutable.
    /// </summary>
    public sealed class ProgramHudSources
    {
        public ProgramHudSources(IFlightComputer computer, IUniverseReader universe, ITakeoverNotes takeover)
        {
            Computer = computer;
            Universe = universe;
            Takeover = takeover;
        }

        public IFlightComputer Computer { get; }
        public IUniverseReader Universe { get; }
        public ITakeoverNotes Takeover { get; }
    }
}

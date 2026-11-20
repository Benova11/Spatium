using Spatium.Core.Flight;

namespace Spatium.Gameplay.Flight
{
    /// <summary>
    /// What the flight-control presenter needs of the flight computer (rules §1: related dependencies behind one facade): the
    /// computer's read model, Core's take-over rule, and the ascent program the session's vehicle brings. Immutable.
    /// </summary>
    public sealed class FlightProgramControls
    {
        public FlightProgramControls(IFlightComputer computer, IProgramTakeoverRules takeover, IAscentProgramSource ascent)
        {
            Computer = computer;
            Takeover = takeover;
            Ascent = ascent;
        }

        public IFlightComputer Computer { get; }
        public IProgramTakeoverRules Takeover { get; }
        public IAscentProgramSource Ascent { get; }
    }
}

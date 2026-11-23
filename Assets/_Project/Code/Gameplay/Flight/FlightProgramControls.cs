using Spatium.Core.Flight;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Flight
{
    /// <summary>
    /// What the flight-control presenter needs of the flight computer (rules §1: related dependencies behind one facade): the
    /// computer's read model, Core's take-over rule, the ascent program the session's vehicle brings, the PROG selection (<c>C</c>)
    /// the landing gear (<c>U</c> stows what is going down and deploys what is not) and the systems keys. Immutable.
    /// </summary>
    public sealed class FlightProgramControls
    {
        public FlightProgramControls(IFlightComputer computer, IProgramTakeoverRules takeover, IAscentProgramSource ascent, IProgramSelection selection,
            ILandingGearReader gear, Spatium.Core.Simulation.ISimulationCheckpoints restores, ISystemsControlInput systems)
        {
            Systems = systems;
            Restores = restores;
            Computer = computer;
            Takeover = takeover;
            Ascent = ascent;
            Selection = selection;
            Gear = gear;
        }

        public IFlightComputer Computer { get; }
        public IProgramTakeoverRules Takeover { get; }
        public IAscentProgramSource Ascent { get; }

        /// <summary>The PROG selector's choice.</summary>
        public IProgramSelection Selection { get; }

        /// <summary>Core's landing-gear model (the legs' targets).</summary>
        public ILandingGearReader Gear { get; }

        /// <summary>Checkpoint restores (a restore keeps the vehicle id: the request counters re-seed on it, S5 T5).</summary>
        public Spatium.Core.Simulation.ISimulationCheckpoints Restores { get; }

        /// <summary>The living vehicle's keys (wings, antenna, dead-band; UX living-vehicle §4).</summary>
        public ISystemsControlInput Systems { get; }
    }
}

using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// One of the flight computer's programs (ascent now; node execution and descent later): a strategy that flies a vehicle
    /// whose input engages it, once per fixed step inside the simulation (<see cref="GuidancePhase"/>). It keeps no state:
    /// its memory travels on the input it returns. Programs are registered in one table (<see cref="IFlightProgramTable"/>);
    /// one program flies a vehicle at a time.
    /// </summary>
    public interface IFlightProgram
    {
        /// <summary>True when <paramref name="input"/> engages this program.</summary>
        bool Engages(in ControlInput input);

        /// <summary>
        /// One step on <paramref name="vehicle"/>: the input to write back — the program's command, still engaged and carrying
        /// its memory, or the program's last command disengaged with its outcome.
        /// </summary>
        ControlInput Step(IVehicleReader vehicle, in ControlInput input);
    }
}

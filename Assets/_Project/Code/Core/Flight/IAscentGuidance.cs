using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// A scripted ascent (the flight computer's ascent program, <see cref="AscentProgram"/>): from the vehicle's state and
    /// the engaged input (its <see cref="ControlInput.Ascent"/> parameters and <see cref="ControlInput.Guidance"/> memory),
    /// the control input for this step. Keeps no state of its own. Run once per fixed step inside the simulation for vehicles
    /// whose input engages it; it never sees a broken vehicle (<see cref="AscentProgram"/> lets go of those first).
    /// </summary>
    public interface IAscentGuidance
    {
        /// <summary>
        /// The input for <paramref name="vehicle"/> this step (attitude hold direction, throttle, staging), still engaged and
        /// carrying the program's memory and the vehicle's structural-break count — or disengaged with its outcome when the
        /// program lets go on its own (<see cref="ProgramOutcome.AscentStagesSpent"/>, <see cref="ProgramOutcome.OrbitMissed"/>).
        /// </summary>
        ControlInput Guide(IVehicleReader vehicle, in ControlInput input);

        /// <summary>
        /// The one completion rule: the target orbit is reached (closed, periapsis within
        /// <see cref="AscentParameters.OrbitTolerance"/> of the target), the commanded throttle is 0 and the engines have
        /// actually stopped (no thrust: the spool-down is over, so the orbit is final).
        /// </summary>
        bool IsComplete(IVehicleReader vehicle, AscentParameters parameters);
    }
}

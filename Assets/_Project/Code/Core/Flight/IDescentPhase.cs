using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// One DESCENT phase (ARMED … LANDED) as a strategy, registered in <see cref="IDescentPhaseTable"/>, which also holds the
    /// transitions as data: a phase only says it is done; the table names the phase that follows. Pure: the phase's memory is
    /// the <see cref="DescentMemory"/> passed by reference.
    /// </summary>
    public interface IDescentPhase
    {
        /// <summary>The phase this strategy flies.</summary>
        ProgramPhase Phase { get; }

        /// <summary>Entered (at engagement, or from the phase before in the same step): sets up what this phase starts from.</summary>
        void Enter(in DescentStep step, ref DescentMemory memory);

        /// <summary>
        /// One step: the command to fly in <paramref name="command"/>; true when the phase is done and the next one takes over
        /// from this step (the command still flies). A phase that gives up releases <see cref="DescentStep.Program"/> itself.
        /// </summary>
        bool Step(in DescentStep step, ref DescentMemory memory, out ControlInput command);

        /// <summary>The status line in this phase (<see cref="IFlightProgram.Status"/>) at <paramref name="now"/>.</summary>
        ProgramStatus Status(IVehicleReader vehicle, in DescentMemory memory, double now);
    }
}

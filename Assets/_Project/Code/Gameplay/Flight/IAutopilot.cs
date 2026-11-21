using Spatium.Core.Flight;

namespace Spatium.Gameplay.Flight
{
    /// <summary>
    /// The flight computer's programs as the HUD drives them (UX §6). The pilot's controls always override (design §5; the
    /// take-over rule is Core's <c>IProgramTakeoverRules</c>). A program is flown inside the simulation, once per fixed step
    /// (Core's <c>GuidancePhase</c>), and its state is the vehicle's (<c>VehicleState.Program</c>); engaging and disengaging
    /// only send counted requests.
    /// </summary>
    public interface IAutopilot
    {
        /// <summary>The ascent program flies the vehicle (or its engage is on its way).</summary>
        bool AscentEngaged { get; }

        /// <summary>
        /// The ascent program finished on its own — Core's completion rule (<c>IAscentGuidance.IsComplete</c>: orbit reached
        /// within <c>AscentParameters.OrbitTolerance</c>, throttle closed, engines stopped); false again once it is engaged.
        /// A pilot's disengage leaves it false.
        /// </summary>
        bool AscentCompleted { get; }

        /// <summary>
        /// Why the last program let go (Core's <see cref="ProgramOutcome"/>: completed, broke up, ascent stages spent, orbit missed,
        /// interrupted by the pilot, …; the numbers in <see cref="Status"/>'s report); <see cref="ProgramOutcome.None"/> while one
        /// is engaged or none ran.
        /// </summary>
        ProgramOutcome Outcome { get; }

        /// <summary>The flight computer's status on the active vehicle (UX §12 <c>fc.active</c>: program, state, phase, status line, outcome, refusal).</summary>
        ProgramStatus Status { get; }

        /// <summary>The program G engages now (UX §6.1: the default selection by context; Core's <c>IFlightComputer.DefaultSelection</c>).</summary>
        FlightProgramId Selection { get; }

        /// <summary>The player picks <paramref name="program"/> in the PROG list; it holds until the context's default changes.</summary>
        void Select(FlightProgramId program);

        /// <summary>Steps the selection to the next program in the PROG list (<c>C</c>).</summary>
        void SelectNext();

        /// <summary>Flies the launch-to-orbit program from the pad.</summary>
        void EngageAscent();

        /// <summary>Engages <paramref name="program"/> (EXEC, DESCENT; the ascent through <see cref="EngageAscent"/>); one at a time.</summary>
        void Engage(FlightProgramId program);

        void Disengage();
    }
}

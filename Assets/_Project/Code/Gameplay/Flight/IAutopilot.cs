using Spatium.Core.Flight;

namespace Spatium.Gameplay.Flight
{
    /// <summary>
    /// The flight computer's programs. The pilot's controls always override (design §5). A program is flown inside the
    /// simulation, once per fixed step (Core's <c>GuidancePhase</c>); engaging and disengaging only hand it over.
    /// </summary>
    public interface IAutopilot
    {
        bool AscentEngaged { get; }

        /// <summary>
        /// The ascent program finished on its own — Core's completion rule (<c>IAscentGuidance.IsComplete</c>: orbit reached
        /// within <c>AscentParameters.OrbitTolerance</c>, throttle closed, engines stopped) — and disengaged itself; false
        /// again once it is engaged.
        /// A pilot's disengage leaves it false.
        /// </summary>
        bool AscentCompleted { get; }

        /// <summary>
        /// Why the ascent program last let go on its own (Core's <c>AscentOutcome</c>: completed, broke up, ascent stages spent
        /// short of orbit — it never fires the payload's stages — or orbit missed); <see cref="AscentOutcome.None"/> while it is
        /// engaged and after a pilot's disengage.
        /// </summary>
        AscentOutcome AscentOutcome { get; }

        /// <summary>Flies the launch-to-orbit program from the pad.</summary>
        void EngageAscent();

        void Disengage();
    }
}

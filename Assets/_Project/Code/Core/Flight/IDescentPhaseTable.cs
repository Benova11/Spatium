namespace Spatium.Core.Flight
{
    /// <summary>DESCENT's phases keyed by <see cref="ProgramPhase"/>, with the transitions between them (<see cref="DescentPhaseTable"/>).</summary>
    public interface IDescentPhaseTable
    {
        /// <summary>DESCENT's phases in flying order (UX §6.1 phase row).</summary>
        System.Collections.Generic.IReadOnlyList<ProgramPhase> Sequence { get; }

        /// <summary>The strategy for <paramref name="phase"/> (ARMED's for <see cref="ProgramPhase.None"/>: not run yet); any other phase throws.</summary>
        IDescentPhase Get(ProgramPhase phase);

        /// <summary>The phase that follows <paramref name="phase"/> when it is done.</summary>
        ProgramPhase Next(ProgramPhase phase);

        /// <summary>
        /// Whether <paramref name="phase"/>'s <paramref name="command"/> carries the landing azimuth's roll (S6 T11): ARMED's actively flown
        /// hold before PDI (engine off) and BRAKING — the roll is made before ignition and kept through the burn; later phases turn the
        /// shortest way, about the booms.
        /// </summary>
        bool HoldsLandingAzimuth(ProgramPhase phase, in ControlInput command);
    }
}

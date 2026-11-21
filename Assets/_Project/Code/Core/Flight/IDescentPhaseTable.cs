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
    }
}

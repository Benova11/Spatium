namespace Spatium.Core.Flight
{
    /// <summary>DESCENT's phases keyed by <see cref="ProgramPhase"/>, with the transitions between them (<see cref="DescentPhaseTable"/>).</summary>
    public interface IDescentPhaseTable
    {
        /// <summary>The strategy for <paramref name="phase"/> (ARMED's for <see cref="ProgramPhase.None"/>: not run yet).</summary>
        IDescentPhase Get(ProgramPhase phase);

        /// <summary>The phase that follows <paramref name="phase"/> when it is done.</summary>
        ProgramPhase Next(ProgramPhase phase);
    }
}

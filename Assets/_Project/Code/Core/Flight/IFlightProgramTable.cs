namespace Spatium.Core.Flight
{
    /// <summary>The one table of flight programs (OCP: a new program is a new entry; no switch on programs elsewhere).</summary>
    public interface IFlightProgramTable
    {
        /// <summary>The program <paramref name="input"/> engages, if any (the first registered that does).</summary>
        bool TryGetEngaged(in ControlInput input, out IFlightProgram program);
    }
}

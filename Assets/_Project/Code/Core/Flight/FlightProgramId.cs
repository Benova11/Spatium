namespace Spatium.Core.Flight
{
    /// <summary>
    /// The flight computer's programs (UX §6.2), a stable id: what <see cref="ControlInput.Program"/> engages and what the UI
    /// lists. Each id has one strategy in <see cref="IFlightProgramTable"/>; nothing switches on it outside that table.
    /// </summary>
    public enum FlightProgramId
    {
        /// <summary>No program flies the vehicle.</summary>
        None = 0,

        /// <summary>ASCENT: pad to the circular parking orbit (flight-dynamics brief §A).</summary>
        Ascent = 1,

        /// <summary>EXEC: flies the plan's next manoeuvre node (brief §B).</summary>
        Execute = 2,

        /// <summary>DESCENT: powered descent from a low periapsis to touchdown on an airless body (brief §D).</summary>
        Descent = 3,
    }
}

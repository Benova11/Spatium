namespace Spatium.Core.Flight
{
    /// <summary>
    /// Why a flight program let go of its vehicle (<see cref="FlightProgramState.Outcome"/>): a stable id the HUD words from its own
    /// text table (UX §6.2, HUD §10), with the numbers in <see cref="FlightProgramState.Report"/>. Decided by the simulation
    /// (<see cref="GuidancePhase"/>) when a program disengages itself, or by the pilot's take-over. The numeric values are
    /// stable (the T1 ascent outcomes keep theirs).
    /// </summary>
    public enum ProgramOutcome
    {
        /// <summary>The program is engaged, or was never engaged.</summary>
        None = 0,

        /// <summary>
        /// The program finished: ascent — orbit reached, engines stopped (<see cref="IAscentGuidance.IsComplete"/>); EXEC — the
        /// node is flown, the residual's magnitude in <see cref="ProgramReport.Value2"/> (m/s); DESCENT — landed and settled (the touchdown
        /// report's outcome is <see cref="Landed"/> … <see cref="VehicleLost"/>, not this).
        /// </summary>
        Completed = 1,

        /// <summary>The vehicle broke up under it (a structural break changed its part set): it will not fly what is left.</summary>
        BrokenUp = 2,

        /// <summary>
        /// Its ascent stages (those up to the payload marker) are spent short of orbit: it will not fire the payload's
        /// stages, so it lets go with the engines stopped.
        /// </summary>
        AscentStagesSpent = 3,

        /// <summary>It cut the engines off, and once they stopped the orbit was not the target (an overshoot or a cut-off short).</summary>
        OrbitMissed = 4,

        /// <summary>The pilot took over (a flight key or the program key; UX §4.3). The engine is left as it was, except for X.</summary>
        InterruptedByPilot = 5,

        /// <summary>EXEC: no stage left that can fire, with Δv still to go (<see cref="ProgramReport.Value1"/>, m/s).</summary>
        PropellantExhausted = 6,

        /// <summary>EXEC/DESCENT: the vehicle could not hold the commanded attitude during the burn; the engine was cut (error in <see cref="ProgramReport.Value1"/>, rad).</summary>
        AttitudeLost = 7,

        /// <summary>DESCENT: settled within every touchdown limit (the touchdown report's <c>Landed</c>).</summary>
        Landed = 8,

        /// <summary>DESCENT: settled upright with a limit exceeded (the report's <c>HardLanding</c>).</summary>
        LandedHard = 9,

        /// <summary>DESCENT: settled beyond the tip angle (the report's <c>Tipped</c>).</summary>
        TippedOver = 10,

        /// <summary>The vehicle was destroyed under the program.</summary>
        VehicleLost = 11,

        /// <summary>EXEC: the engine did not light (no ignition left, propellant unsettled); the node is kept.</summary>
        IgnitionFailed = 12,

        /// <summary>
        /// The program refused when the simulation first ran it (its engage conditions failed): the reason is in
        /// <see cref="FlightProgramState.Refusal"/>.
        /// </summary>
        Refused = 13,

        /// <summary>
        /// DESCENT: the guidance needed more than full thrust for longer than the abort time in braking (brief §D guard:
        /// "abort prompt") — the site cannot be reached from here; the program lets go with the engine running.
        /// </summary>
        SiteUnreachable = 14,

        /// <summary>EXEC: the node it was flying left the plan (deleted or replaced) before the burn.</summary>
        NodeRemoved = 15,

        /// <summary>
        /// ASCENT: powered guidance had not converged <see cref="GuidanceTuning.ConvergenceTimeout"/> after the hand-over or the last
        /// ignition (astrodynamics review: it used to fly prograde indefinitely); the program lets go with the engines as they are.
        /// </summary>
        GuidanceDidNotConverge = 16,

        /// <summary>ASCENT: the stages up to the payload marker cannot give the |v_go| the converged solution needs (Value1 short by, m/s).</summary>
        InsufficientDeltaV = 17,

        /// <summary>
        /// EXEC: the vehicle crossed into another body's sphere of influence during the burn; the engine was cut that step (the node's
        /// vector, energy and μ belong to the old frame). <see cref="ProgramReport.Value1"/> = Δv_go along the burn (m/s); the node is
        /// kept.
        /// </summary>
        FrameChanged = 18,

        /// <summary>ENTRY: the capsule left the atmosphere again (climbing through the interface above circular speed): Value1 the speed (m/s).</summary>
        SkippedOut = 19,

        /// <summary>The bus died (M6 brief §1): the program halts, the plan is kept; re-engage after the bus restarts.</summary>
        PowerLost = 20,
    }
}

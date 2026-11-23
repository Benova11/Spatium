namespace Spatium.Core.Flight
{
    /// <summary>
    /// What a running program's status line says (UX §6.1 third row, §4.2 burn block), a stable id with its numbers in
    /// <see cref="ProgramStatus"/> (meaning per kind; SI).
    /// </summary>
    public enum ProgramStatusKind
    {
        None = 0,

        /// <summary>EXEC ORIENT: Value1 attitude error to the node vector (rad), Value2 time to ignition (s).</summary>
        Orienting = 1,

        /// <summary>EXEC WAIT/SETTLE: Value1 time to ignition (s), Value2 Δv of the node (m/s), Value3 attitude error (rad).</summary>
        IgnitionIn = 2,

        /// <summary>EXEC BURN/TRIM/CUT-OFF: Value1 remaining Δv (m/s), Value2 NaN (the time left is the burn read-out's, <see cref="Planning.INodeExecutionStatus.TryGetBurn"/>), Value3 attitude error (rad).</summary>
        Burning = 3,

        /// <summary>EXEC STAGE: "Press SPACE to stage - program continues". Value1 remaining Δv (m/s), Index the dry stage's activation.</summary>
        StageToContinue = 4,

        /// <summary>DESCENT ARMED: Value1 time to PDI (s), Value2 range to the site (m).</summary>
        PdiIn = 10,

        /// <summary>DESCENT BRAKING/APPROACH: Value1 range to the site (m), Value2 time to go to the gate (s), Value3 hover time left (s).</summary>
        SiteAhead = 11,
        /// <summary>
        /// DESCENT BRAKING (UX return-and-entry §16): Value1 the Δv margin — the stage's Δv over what a full-thrust stop from now
        /// spends (m/s), Value2 the braking throttle (0..1), Value3 range to the site (m).
        /// </summary>
        BrakingMargin = 14,

        /// <summary>DESCENT TERMINAL: Value1 the commanded descent rate (m/s, negative down), Value2 radar altitude (m).</summary>
        RateOfDescent = 12,

        /// <summary>DESCENT CONTACT/LANDED: Value1 sink rate at contact (m/s).</summary>
        Contact = 13,

        /// <summary>ASCENT: the as-built HUD shows its own ascent lines; Value1 the guidance time-to-go once guided (s).</summary>
        Ascending = 20,

        /// <summary>
        /// ASCENT from a surface, LIFT-OFF: Value1 the departing stage's thrust-to-weight now, Value2 the release T/W, Index the activation it
        /// lit ahead (−1 before ignition).
        /// </summary>
        LiftOff = 30,

        /// <summary>
        /// ASCENT from a surface, RISE … CUT-OFF (UX §6.1, gate S9): Value1 the guidance's time-to-go (s; NaN open loop), Value2 the Δv to go
        /// (m/s), Value3 the target apoapsis altitude (m), Index the target periapsis altitude (m, whole).
        /// </summary>
        Climbing = 31,

        /// <summary>ENTRY PREP: Value1 time to the interface (s), Index the first checklist step not done (<see cref="EntryPrepStep"/>).</summary>
        EntryPrep = 40,

        /// <summary>ENTRY ARMED … FINAL: Value1 range error (m, + long), Value2 the bank flown — the vehicle's command, not guidance's (rad), Value3 crossrange (m); Index the reversals.</summary>
        EntryFlight = 41,

        /// <summary>ENTRY CHUTES/SPLASHDOWN: Value1 the vertical speed (m/s), Value2 altitude (m).</summary>
        EntryDescent = 42,
    }
}

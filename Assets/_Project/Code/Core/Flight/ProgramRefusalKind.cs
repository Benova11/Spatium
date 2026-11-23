namespace Spatium.Core.Flight
{
    /// <summary>
    /// Why a program cannot engage (UX §6.2 refusals), a stable id; the numbers the sentence needs travel in
    /// <see cref="ProgramRefusal"/> (named per kind below; SI).
    /// </summary>
    public enum ProgramRefusalKind
    {
        /// <summary>Available.</summary>
        None = 0,

        /// <summary>No reaction wheels or gimbals: "Programs unavailable - no attitude control".</summary>
        NoAttitudeControl = 1,

        /// <summary>The vehicle is not flying free (destroyed, or held on the ground where the program does not apply).</summary>
        NotFlying = 2,

        /// <summary>ASCENT: no ascent parameters were given with the engage.</summary>
        NoAscentProgram = 3,

        /// <summary>EXEC: the plan has no node.</summary>
        NoManoeuvre = 10,

        /// <summary>EXEC: the plan's nodes are all in the past. <see cref="ProgramRefusal.Index"/> = the last node's index (0-based).</summary>
        ManoeuvreInPast = 11,

        /// <summary>EXEC: no stage can fire for the burn (no ignitions left). <see cref="ProgramRefusal.Index"/> = the stage's activation.</summary>
        NoIgnitionsLeft = 12,

        /// <summary>EXEC: the path does not reach the next node (it ends before it). <see cref="ProgramRefusal.Index"/> = node index.</summary>
        ManoeuvreUnreachable = 13,

        /// <summary>
        /// EXEC: past the node's engage-by — the turn to the burn vector cannot finish before ignition (UX return-and-entry §4).
        /// Value1 = the turn time (s), Value2 = the time to ignition (s), <see cref="ProgramRefusal.Index"/> = node index.
        /// </summary>
        TooLateToTurn = 14,

        /// <summary>DESCENT: the reference body has an atmosphere. <see cref="ProgramRefusal.Body"/> = the body.</summary>
        NotAirless = 20,

        /// <summary>
        /// DESCENT: periapsis too high and the vehicle above the engage altitude. Value1 = periapsis altitude above the datum (m),
        /// Value2 = the limit (m), Body = the body.
        /// </summary>
        PeriapsisTooHigh = 21,

        /// <summary>DESCENT: local T/W at full throttle too low. Value1 = T/W, Value2 = needed, Body = the body.</summary>
        ThrustToWeightLow = 22,

        /// <summary>DESCENT: the engines cannot throttle below hover. Value1 = minimum throttle, Value2 = hover throttle (0..1).</summary>
        MinimumThrottleAboveHover = 23,

        /// <summary>DESCENT: the vehicle has no landing legs.</summary>
        NoLegs = 24,

        /// <summary>DESCENT: not enough Δv for the descent. Value1 = Δv needed (m/s), Value2 = Δv available (m/s).</summary>
        DeltaVShort = 25,

        /// <summary>DESCENT: no engine that can fire.</summary>
        NoEngine = 26,

        /// <summary>DESCENT: the site is on another body than the vehicle's reference body. Body = the site's body.</summary>
        SiteOnAnotherBody = 27,

        /// <summary>
        /// DESCENT: engaged below the high gate (re-engaging after a take-over) with the site outside the approach envelope — farther
        /// than the high gate's uprange. Value1 = the horizontal distance to the site (m), Value2 = the limit (m).
        /// </summary>
        SiteOutOfReach = 28,

        /// <summary>ASCENT from a surface: the vehicle is not landed (Situation Landed).</summary>
        NotLanded = 30,

        /// <summary>ASCENT from a surface: no stage lights after a release (nothing to fly up on).</summary>
        NoAscentStage = 31,

        /// <summary>ENTRY: the reference body has no atmosphere with an entry corridor. Body = the reference body.</summary>
        NoAtmosphere = 32,

        /// <summary>ENTRY: the path does not reach the entry interface (and the vehicle is not inside it).</summary>
        NoEntry = 33,

        /// <summary>ENTRY: no heat shield aboard.</summary>
        NoHeatShield = 34,
    }
}

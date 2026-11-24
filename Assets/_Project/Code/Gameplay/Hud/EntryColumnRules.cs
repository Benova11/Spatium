namespace Spatium.Gameplay.Hud
{
    /// <summary>Which instrument column the flight cluster's right side shows (UX return-and-entry §9.1): one value, one table in the UI.</summary>
    public enum HudColumn
    {
        /// <summary>Propulsion only (orbit, ascent).</summary>
        Standard,

        /// <summary>The landing column (airless body, planning UX §7).</summary>
        Surface,

        /// <summary>The entry column (EI − prep window to splash, UX return-and-entry §9).</summary>
        Entry,
    }

    /// <summary>
    /// The entry column's rules (UX return-and-entry §8–§10), decided once here and read by the entry read model: when the entry column
    /// replaces the landing column, the readouts' grades, when the γ gauge gives way to the bank indicator. Pure functions of SI values and
    /// the HUD's tunables; every limit is Core's.
    /// </summary>
    public static class EntryColumnRules
    {
        /// <summary>
        /// The column by regime: entry wins over the surface column (an airless body has no corridor, so they never meet in flight).
        /// </summary>
        public static HudColumn Select(bool entry, bool surface) => entry ? HudColumn.Entry : surface ? HudColumn.Surface : HudColumn.Standard;

        /// <summary>
        /// The entry regime (S5 review: never the pad or a powered ascent) for a vehicle that can come home through this air (a heat shield
        /// or parachutes aboard, the body has a corridor): above the interface, inside the prep window before it on an entry path; inside it,
        /// once it came in from above (<paramref name="entered"/>, the caller's latch) or falls unpowered through the air; down, only after an
        /// entry (the report).
        /// </summary>
        public static bool ShowsEntry(bool corridor, bool recoverable, bool aboveInterface, double timeToInterface, double prepSeconds,
            bool fallingUnpowered, bool entered, bool down)
        {
            if (!corridor || !recoverable)
            {
                return false;
            }

            if (down)
            {
                return entered;
            }

            return aboveInterface ? timeToInterface > 0 && timeToInterface < prepSeconds : entered || fallingUnpowered;
        }

        /// <summary>Falling through the air with no thrust (the cockpit's entry phase too): descending, engines off.</summary>
        public static bool FallingUnpowered(bool inAir, double verticalSpeed, double thrust) => inAir && verticalSpeed < 0 && !(thrust > 0);

        /// <summary>A reading against its limit: caution from <paramref name="caution"/> of it, warning from <paramref name="warning"/>.</summary>
        public static ReadoutLevel Grade(double value, double limit, double caution, double warning) =>
            !(limit > 0) || double.IsInfinity(limit) ? ReadoutLevel.None
            : value >= warning * limit ? ReadoutLevel.Warning
            : value >= caution * limit ? ReadoutLevel.Caution
            : ReadoutLevel.None;

        /// <summary>SHIELD: caution when less than <paramref name="caution"/> of the ablator is left.</summary>
        public static ReadoutLevel ShieldLevel(double ablator, double initial, double caution) =>
            initial > 0 && ablator < caution * initial ? ReadoutLevel.Caution : ReadoutLevel.None;

        /// <summary>Capture (§9.3): the air has taken hold — the sensed acceleration reaches <paramref name="captureAcceleration"/> (m/s²).</summary>
        public static bool Captured(double sensed, double captureAcceleration) => sensed >= captureAcceleration;

        /// <summary>
        /// Gate S8: the periapsis is the planned entry — the current path enters this body's atmosphere inside the corridor (or is already
        /// captured) — so it reads <c>(entry)</c>, not a periapsis-in-the-atmosphere caution, which stays for every other low periapsis. Only a
        /// periapsis below the entry interface <paramref name="interfaceAltitude"/> (m) is the entry (S6 UX gate SF7: the outbound coast's
        /// 755.7 km periapsis read <c>(entry)</c> because the free return's later entry was predicted).
        /// </summary>
        public static bool PeriapsisIsEntry(bool entersThisBody, Spatium.Core.Planning.EntryCorridorFit fit, double periapsisAltitude, double interfaceAltitude) =>
            entersThisBody && periapsisAltitude < interfaceAltitude
            && (fit == Spatium.Core.Planning.EntryCorridorFit.InCorridor || fit == Spatium.Core.Planning.EntryCorridorFit.Captures);

        /// <summary>Gate S8: under a canopy in the air below <paramref name="collapseBelow"/> (m) the ORBIT block shows only its header.</summary>
        public static bool OrbitCollapsed(bool canopyOut, bool inAir, double altitude, double collapseBelow) => canopyOut && inAir && altitude < collapseBelow;
    }
}

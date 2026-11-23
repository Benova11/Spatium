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
        /// The entry column shows for a vehicle that can come home through this air (a heat shield or parachutes aboard, the body has a
        /// corridor) from <paramref name="prepSeconds"/> before the interface (or inside it), and stays after it is down (the report).
        /// </summary>
        public static bool ShowsEntry(bool corridor, bool recoverable, double altitude, double interfaceAltitude, double timeToInterface,
            double prepSeconds, bool down) =>
            corridor && recoverable && (down || altitude < interfaceAltitude || timeToInterface < prepSeconds);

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
    }
}

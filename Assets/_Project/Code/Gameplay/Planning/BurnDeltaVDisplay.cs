namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// Which Δv the burn line shows (planning UX §4.2; as built §16): the node's planned Δv until the burn begins, then the Δv to go.
    /// Under EXEC's energy cut-off Core reports an energy-equivalent Δv to go ((ε_target − ε)/|v|), which before a large burn reads
    /// above the plan (3,802 against 3,160 m/s for the TLI) — so the planned figure stands until ignition, and the energy-equivalent
    /// one only while burning. One rule for the HUD's burn block and the map's strip.
    /// </summary>
    public static class BurnDeltaVDisplay
    {
        /// <summary>The Δv to show: <paramref name="remaining"/> once <paramref name="begun"/>, else <paramref name="planned"/> (m/s).</summary>
        public static double Shown(bool begun, double planned, double remaining) => begun ? remaining : planned;

        /// <summary>The Δv to show for <paramref name="burn"/>: begun once its ignition has come (sensed baseline taken) or it fires.</summary>
        public static double Shown(BurnReadout burn) => Shown(burn.IsSensed || burn.IsFiring, burn.DeltaVPlanned, burn.DeltaVRemaining);
    }
}

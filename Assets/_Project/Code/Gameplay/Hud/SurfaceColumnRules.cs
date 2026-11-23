namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The landing column's rules (planning UX §6.3, §7.2), decided once here and read by the landing read model: when the surface
    /// column replaces the atmosphere column, when radar altitude is the primary altitude, when the STOP gauge and the cross-pointer
    /// show, and their grades. Pure functions of SI values and the HUD's tunables.
    /// </summary>
    public static class SurfaceColumnRules
    {
        /// <summary>
        /// The surface column shows on an airless body below its surface-frame ceiling (Moon 15 km), or while DESCENT flies; never
        /// out of flight data (NaN radar altitude).
        /// </summary>
        public static bool ShowsColumn(double atmosphereHeight, double altitude, double surfaceFrameCeiling, bool descentEngaged)
        {
            bool airless = !(atmosphereHeight > 0);
            return airless && (descentEngaged || altitude < surfaceFrameCeiling);
        }

        /// <summary><c>RDR</c> is the primary altitude below <paramref name="primaryBelow"/> (m) of radar altitude.</summary>
        public static bool RadarPrimary(double radarAltitude, double primaryBelow) => radarAltitude < primaryBelow;

        /// <summary>
        /// The STOP gauge shows while Core's stop height is known — in any regime, braking included (UX return-and-entry §16: Core
        /// integrates the full-thrust surface-retrograde stop) — and there is a fall to stop: under DESCENT, or sinking. Climbing outside
        /// DESCENT (a lift-off, the ascent's cut-off) there is none (S5 T8: the cut-off drew a full red bar).
        /// </summary>
        public static bool StopShown(double stopHeight, double verticalSpeed, bool descentEngaged) =>
            !double.IsNaN(stopHeight) && (descentEngaged || verticalSpeed < 0);

        /// <summary>The gauge's fill, STOP / RDR (0 when not descending; +∞ when full thrust cannot stop).</summary>
        public static double StopFraction(double stopHeight, double radarAltitude) =>
            radarAltitude > 0 ? stopHeight / radarAltitude : double.PositiveInfinity;

        /// <summary>The gauge's grade: caution from <paramref name="caution"/> of RDR, warning from <paramref name="warning"/>.</summary>
        public static ReadoutLevel StopLevel(double fraction, double caution, double warning) =>
            fraction >= warning ? ReadoutLevel.Warning : fraction >= caution ? ReadoutLevel.Caution : ReadoutLevel.None;

        /// <summary>
        /// <c>IGN in</c> shows in the STOP row while the engine is off and an impact is predicted (UX §7.2): Core's latest-ignition time
        /// (finite), the gauge applying.
        /// </summary>
        public static bool IgnitionShown(double ignitionLatest, double timeToImpact, bool engineFiring) =>
            !engineFiring && !double.IsNaN(ignitionLatest) && !double.IsInfinity(ignitionLatest) && !double.IsNaN(timeToImpact);

        /// <summary>
        /// <c>CLR</c> (UX return-and-entry §6.1, S5 T8) shows in the surface column while a powered flight climbs away from the ground outside
        /// DESCENT — the airless ascent.
        /// </summary>
        public static bool ClearanceShown(bool surfaceColumn, bool landed, bool descentEngaged, double thrust) =>
            surfaceColumn && !landed && !descentEngaged && thrust > 0;

        /// <summary>
        /// CLR's grade (§6.1): caution under <paramref name="caution"/> m, warning under <paramref name="warning"/> m — when the least comes
        /// ahead (<paramref name="leastIn"/> &gt; 0 s). A path whose least is where the vehicle is now climbs away from the ground (a lift-off):
        /// nothing to warn of (S5 T8: every lift-off read red).
        /// </summary>
        public static ReadoutLevel ClearanceLevel(double least, double leastIn, double caution, double warning) =>
            !(leastIn > 0) ? ReadoutLevel.None : least < warning ? ReadoutLevel.Warning : least < caution ? ReadoutLevel.Caution : ReadoutLevel.None;

        /// <summary>The cross-pointer shows below <paramref name="below"/> (m) of radar altitude.</summary>
        public static bool CrossPointer(double radarAltitude, double below) => radarAltitude < below;

        /// <summary>
        /// VS reads caution below the cross-pointer height when descending faster than RDR / <paramref name="seconds"/> (UX §7.2).
        /// </summary>
        public static bool DescentRateCaution(double verticalSpeed, double radarAltitude, double below, double seconds) =>
            radarAltitude < below && -verticalSpeed > radarAltitude / seconds;

        /// <summary>A site's slope grade: caution above <paramref name="caution"/>, warning above the contact model's limit (rad).</summary>
        public static ReadoutLevel SlopeLevel(double slope, double caution, double limit) =>
            slope > limit ? ReadoutLevel.Warning : slope > caution ? ReadoutLevel.Caution : ReadoutLevel.None;
    }
}

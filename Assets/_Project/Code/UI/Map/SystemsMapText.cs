using Spatium.Gameplay.Map;

namespace Spatium.UI.Map
{
    /// <summary>
    /// The map's living-vehicle words (UX living-vehicle §3), one table: the rail markers (<c>Shadow in 12m</c>, <c>Sunrise in 34m</c>,
    /// <c>LOS in 4m</c>, <c>AOS in 32m</c>), the ORBIT header's source and the node panel's ignition advisory.
    /// </summary>
    static class SystemsMapText
    {
        public const string Tracked = " · TRACKED";
        public const string Onboard = " · ONBOARD";
        public const string SourceHover = "TRACKED: measured from the ground. ONBOARD: own navigation. Same accuracy here.";

        /// <summary>A rail marker's word before <c>in …</c>.</summary>
        public static string Word(MapMarkerKind kind) => kind switch
        {
            MapMarkerKind.ShadowEntry => "Shadow",
            MapMarkerKind.ShadowExit => "Sunrise",
            MapMarkerKind.SignalLoss => "LOS",
            MapMarkerKind.SignalAcquisition => "AOS",
            _ => string.Empty,
        };

        /// <summary>The hover card's rail line: <c>In shadow 46m 30s (Moon)</c>, <c>LOS 46m 30s (behind the Moon)</c>, <c>LOS 12m (no station in view)</c>.</summary>
        public static string Rail(bool shadow, string length, string body) =>
            shadow ? "In shadow " + length + (body.Length > 0 ? " (" + body + ")" : string.Empty)
                : "LOS " + length + (body.Length > 0 ? " (behind the " + body + ")" : " (no station in view)");

        /// <summary>
        /// The node panel's advisory when the ignition falls in an arc: <c>Ignition in LOS (behind the Moon) and in shadow - flown on board</c>, or
        /// either half alone; empty when neither.
        /// </summary>
        public static string Ignition(bool lost, string occulter, bool shadow)
        {
            if (!lost && !shadow)
            {
                return string.Empty;
            }

            string los = !lost ? string.Empty : occulter.Length > 0 ? "in LOS (behind the " + occulter + ")" : "in LOS (no station in view)";
            string dark = shadow ? "in shadow" : string.Empty;
            return "Ignition " + los + (lost && shadow ? " and " : string.Empty) + dark + " - flown on board";
        }
    }
}

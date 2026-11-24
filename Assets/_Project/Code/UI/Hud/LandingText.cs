using Spatium.Core.Flight;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The landing's words (planning UX §7.2, §7.5, §7.6): the one table for the LEGS row, the touchdown report's causes and limits and
    /// the redesignation's refusals. Numbers come in from Core (the report, <c>TouchdownLimits</c>, DESCENT's reach), never from here.
    /// </summary>
    public sealed class LandingText
    {
        static readonly System.Globalization.CultureInfo Invariant = System.Globalization.CultureInfo.InvariantCulture;

        /// <summary>The STOP row's figure when full thrust cannot stop the fall (Core's stop height +∞).</summary>
        public const string CannotStop = "cannot stop";

        /// <summary>The STOP row's frame word after its unit (UX gate S6 re-run N3: the ALT block's own word — <c>STOP  +11.9 km RDR</c>).</summary>
        public const string StopFrame = "RDR";

        /// <summary>The STOP row's caption while the engine is off with an impact ahead: the latest ignition, <c>IGN in 12s</c>.</summary>
        public const string IgnitionIn = "IGN in ";

        readonly IUnitFormatter _format;
        readonly FormattedValue _first = new FormattedValue();
        readonly FormattedValue _second = new FormattedValue();

        public LandingText(IUnitFormatter format)
        {
            _format = format;
        }

        /// <summary>
        /// The SITE row (review N7; re-run N3 its own row): <c>140 km</c> — whole kilometres from 100 km (the decimals are noise there), else the
        /// formatter's distance.
        /// </summary>
        public static string SiteRange(double range, string distance) =>
            range >= 100e3 ? System.Math.Round(range / 1000.0).ToString("0", Invariant) + NoBreak + "km" : distance.Replace(' ', NoBreak);

        /// <summary>The SLOPE row (re-run N3): <c>1.2°</c>.</summary>
        public static string Slope(string slopeDegrees) => slopeDegrees + "°";

        /// <summary>The value-unit join (SF10: U+00A0, the HUD font has no narrow no-break space).</summary>
        const char NoBreak = (char)0x00A0;

        /// <summary>
        /// The SURFACE block's position row (UX return-and-entry §5.1, gate S10): <c>0.71 N  23.47 E · elev −1 938 m</c> — the elevation is the
        /// ALT DATUM figure (one source), so the datum is named once, in the altitude block. Two lines (UX gate leftover, S6 T6): the 196 px
        /// block wrapped <c>elev</c> mid-value; the elevation gets its own line.
        /// </summary>
        public static string SurfacePosition(double latitudeDeg, double longitudeDeg, string elevation) =>
            System.Math.Abs(latitudeDeg).ToString("0.00", Invariant) + (latitudeDeg < 0 ? " S  " : " N  ")
            + System.Math.Abs(longitudeDeg).ToString("0.00", Invariant) + (longitudeDeg < 0 ? " W" : " E") + "\nelev " + elevation;

        /// <summary>The Sun row: <c>SUN   12.4 deg  az 094   rising 0.51 deg/h</c>; below the horizon <c>- Sun set</c> follows.</summary>
        public static string SurfaceSun(double elevationDeg, double azimuthDeg, double rateDegPerHour)
        {
            string row = "SUN   " + elevationDeg.ToString("0.0", Invariant) + " deg  az " + azimuthDeg.ToString("000", Invariant) + "   "
                         + (rateDegPerHour >= 0 ? "rising " : "setting ") + System.Math.Abs(rateDegPerHour).ToString("0.00", Invariant) + " deg/h";
            return elevationDeg < 0 ? row + " - Sun set" : row;
        }

        /// <summary>The parent row: <c>EARTH  58.2 deg  az 241   phase 37% (waning)</c>.</summary>
        public static string SurfaceParent(string name, double elevationDeg, double azimuthDeg, double phase, bool waxing) =>
            name.ToUpperInvariant() + "  " + elevationDeg.ToString("0.0", Invariant) + " deg  az " + azimuthDeg.ToString("000", Invariant) + "   phase "
            + (phase * 100.0).ToString("0", Invariant) + "% (" + (waxing ? "waxing" : "waning") + ")";

        /// <summary>The LEGS row's word for the legs' summary state.</summary>
        public static string LegsWord(LegState state)
        {
            switch (state)
            {
                case LegState.Stowed: return "STOWED";
                case LegState.Stowing: return "STOWING";
                case LegState.Deploying: return "DEPLOYING";
                case LegState.Down: return "DOWN";
                case LegState.Loaded: return "LOADED";
                case LegState.Bottomed: return "BOTTOMED";
                default: return string.Empty;
            }
        }

        /// <summary>
        /// The touchdown line from <see cref="AlertKind.Touchdown"/>'s code (<see cref="TouchdownAlertCode"/>) and its two values, with
        /// the part that broke during the touchdown (<paramref name="broken"/>, empty for none) at its end: "…; strut broke".
        /// </summary>
        public string Touchdown(int code, double value, double limit, string broken, string body)
        {
            string line = TouchdownLine(code, value, limit, body);
            return broken.Length == 0 ? line : line + "; " + broken + " broke";
        }

        string TouchdownLine(int code, double value, double limit, string body)
        {
            TouchdownOutcome outcome = TouchdownAlertCode.Outcome(code);
            TouchdownLimit cause = TouchdownAlertCode.Cause(code);
            TouchdownLimit legCause = TouchdownAlertCode.LegCause(code);
            string leg = TouchdownAlertCode.Leg(code).ToString(System.Globalization.CultureInfo.InvariantCulture);
            string legText = legCause == TouchdownLimit.LegBottomed ? "leg " + leg + " stroke bottomed"
                : legCause == TouchdownLimit.LegOverloaded ? "leg " + leg + " overloaded"
                : string.Empty;
            switch (outcome)
            {
                case TouchdownOutcome.Landed:
                    _format.Speed(value, _first);
                    _format.Speed(limit, _second);
                    return "Touchdown " + AlertText.WithUnit(_first) + " vertical, " + AlertText.WithUnit(_second) + " horizontal - within leg limits (" + body + ")";
                case TouchdownOutcome.Tipped:
                    _format.Degrees(value, _first);
                    _format.Degrees(limit, _second);
                    return "Vehicle tipped over - tilt " + AlertText.WithUnit(_first) + ", beyond the " + AlertText.WithUnit(_second) + " tip angle (" + body + ")";
                case TouchdownOutcome.HardLanding:
                    string tail = legText.Length > 0 ? "; " + legText : string.Empty;
                    switch (cause)
                    {
                        case TouchdownLimit.SinkRate:
                            _format.Speed(value, _first);
                            _format.Speed(limit, _second);
                            return "Hard landing " + AlertText.WithUnit(_first) + " vertical - above the " + AlertText.WithUnit(_second) + " leg limit" + tail;
                        case TouchdownLimit.HorizontalSpeed:
                            _format.Speed(value, _first);
                            _format.Speed(limit, _second);
                            return "Hard landing " + AlertText.WithUnit(_first) + " horizontal - above the " + AlertText.WithUnit(_second) + " leg limit" + tail;
                        case TouchdownLimit.Slope:
                            _format.Degrees(value, _first);
                            _format.Degrees(limit, _second);
                            return "Hard landing on a " + AlertText.WithUnit(_first) + " slope - above the " + AlertText.WithUnit(_second) + " limit" + tail;
                        default:
                            return legText.Length > 0 ? "Hard landing - " + legText : "Hard landing - a touchdown limit was exceeded (" + body + ")";
                    }

                default:
                    return "Touchdown (" + body + ")";
            }
        }

        /// <summary>A refused redesignation (UX §7.5: "Site beyond reach - 1.8 km downrange, 1.2 km reachable").</summary>
        public string Redesignation(int outcome, double requested, double reachable)
        {
            switch ((RedesignationOutcome)outcome)
            {
                case RedesignationOutcome.BeyondReach:
                    _format.Distance(requested, _first);
                    _format.Distance(reachable, _second);
                    return "Site beyond reach - " + AlertText.WithUnit(_first) + " asked, " + AlertText.WithUnit(_second) + " reachable";
                case RedesignationOutcome.BelowFloor:
                    return "Site fixed - too low to redesignate";
                case RedesignationOutcome.NotInApproach:
                    return "Redesignation works in APPROACH only";
                case RedesignationOutcome.SiteFlownByDescent:
                    return "Site fixed - DESCENT is flying it; move it with the redesignation keys";
                default:
                    _format.Distance(requested, _first);
                    return "Site moved " + AlertText.WithUnit(_first);
            }
        }
    }
}

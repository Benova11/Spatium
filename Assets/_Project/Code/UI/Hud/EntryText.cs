using System.Globalization;
using Spatium.Core.Recovery;
using Spatium.Core.Vehicles;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// Words and numbers for the entry column (UX return-and-entry §9.1–§9.2, §10.1, §10.3): the G meter's line, HEAT, SHIELD, BOND, the
    /// bank label, γ, RNG/XR/PRED, the CHUTES rows and the splashdown line — the one text family for them (the HUD and the cockpit's
    /// display page format through it alike). SI values in; strings are built per call — the callers key them on quantised inputs.
    /// </summary>
    public sealed class EntryText
    {
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>The G meter's full scale (UX §9.2: 0–15 g), m/s² — the HUD's and the cockpit's meter alike.</summary>
        public const double GFullScale = 15.0 * Spatium.Core.Math.PhysicalConstants.StandardGravity;
        readonly IUnitFormatter _format;
        readonly FormattedValue _a = new FormattedValue(), _b = new FormattedValue(), _c = new FormattedValue();
        readonly FormattedValue _gamma = new FormattedValue(), _range = new FormattedValue(), _crossrange = new FormattedValue(), _miss = new FormattedValue();

        public EntryText(IUnitFormatter format)
        {
            _format = format;
        }

        /// <summary>A sensed acceleration in g, 1 dp, no unit (<c>6.8</c>).</summary>
        public static string G(double metresPerSecondSquared) =>
            double.IsNaN(metresPerSecondSquared) || double.IsInfinity(metresPerSecondSquared) ? FormattedValue.Unknown
                : (metresPerSecondSquared / Spatium.Core.Math.PhysicalConstants.StandardGravity).ToString("0.0", Invariant);

        /// <summary>The G meter's second line: <c>peak 7.1  lim 12</c> (no limit without crew).</summary>
        public static string GPeak(double peak, double limit) =>
            "peak " + G(peak) + (double.IsInfinity(limit) || double.IsNaN(limit) ? string.Empty : "  lim " + G(limit).Replace(".0", string.Empty));

        /// <summary><c>HEAT 2.31 MW/m²</c>'s value; its hover line <c>heat load 18.2 kJ/cm²</c>.</summary>
        public string Heat(double flux)
        {
            _format.HeatFlux(flux, _a);
            return AlertText.WithUnit(_a);
        }

        public string HeatLoad(double load)
        {
            _format.HeatLoad(load, _a);
            return "heat load " + AlertText.WithUnit(_a);
        }

        /// <summary><c>151/170 kg</c>; a dash without a shield.</summary>
        public static string Shield(bool hasShield, double ablator, double initial) =>
            !hasShield ? FormattedValue.Unknown : ablator.ToString("0", Invariant) + "/" + initial.ToString("0", Invariant) + " kg";

        /// <summary><c>318 / 560 K</c>.</summary>
        public static string Bond(double temperature, double limit) =>
            double.IsNaN(temperature) ? FormattedValue.Unknown : temperature.ToString("0", Invariant) + " / " + limit.ToString("0", Invariant) + " K";

        /// <summary>
        /// The one bank formatter (UX gate B7): <c>62 R</c>, <c>45 L</c>, <c>0</c>, <c>180</c> — deg from lift up about the air velocity,
        /// + right (Core's <c>BankGeometry</c>: the lift toward v̂ × û). The dial's label, the PROGRAM block and the cockpit page all print through it.
        /// </summary>
        public static string Bank(double radians)
        {
            if (double.IsNaN(radians))
            {
                return FormattedValue.Unknown;
            }

            double deg = radians * 180.0 / System.Math.PI;
            long whole = (long)System.Math.Round(System.Math.Abs(deg));
            return whole == 0 || whole == 180 ? whole.ToString(Invariant) : whole.ToString(Invariant) + (deg > 0 ? " R" : " L");
        }

        /// <summary>
        /// The bank indicator's label: <c>BANK 62 R · cmd 65 R</c>, with <c>· reversal 1</c> once guidance has flown one; under ENTRY the mode
        /// on its own first line (UX §9.3; S5 T9's four; gate S2: at most two lines, the cluster never widens): <c>GUIDED</c>, <c>BANK MAN</c>,
        /// <c>BACKUP const bank</c>, and SPIN said for what it is — <c>SPIN - EMERGENCY ≈15 g, above the 12 g crew limit</c>.
        /// </summary>
        public static string BankLabel(double bank, double command, in Spatium.Gameplay.Hud.EntryGuidanceCue cue, double crewLimit)
        {
            string body = "BANK " + Bank(bank) + " · cmd " + Bank(command)
                          + (cue.Reversals > 0 ? " · reversal " + cue.Reversals.ToString(Invariant) : string.Empty);
            return cue.Mode.HasValue ? ModeWords(cue.Mode.Value, cue.PredictedPeak, crewLimit) + "\n" + body : body;
        }

        /// <summary>ENTRY's mode as the HUD says it; SPIN carries its g against the crew limit (it is the one mode above it).</summary>
        public static string ModeWords(Spatium.Core.Flight.EntryGuidanceMode mode, double predictedPeak, double crewLimit)
        {
            switch (mode)
            {
                case Spatium.Core.Flight.EntryGuidanceMode.Manual: return "BANK MAN";
                case Spatium.Core.Flight.EntryGuidanceMode.Backup: return "BACKUP const bank";
                case Spatium.Core.Flight.EntryGuidanceMode.Spin:
                    string g = double.IsNaN(predictedPeak) || predictedPeak <= 0 ? string.Empty : " ≈" + G(predictedPeak).Replace(".0", string.Empty) + " g,";
                    string limit = double.IsNaN(crewLimit) || double.IsInfinity(crewLimit) ? " above the crew limit"
                        : " above the " + G(crewLimit).Replace(".0", string.Empty) + " g crew limit";
                    return "SPIN - EMERGENCY" + g + limit;
                default: return "GUIDED";
            }
        }

        /// <summary>A distance along the surface: <c>1 412.0 km</c> (the entry family, gate S6: km 1 dp from 1 km, m below).</summary>
        public string Range(double metres)
        {
            _format.EntryDistance(metres, _range);
            return AlertText.WithUnit(_range);
        }

        /// <summary><c>8.2 km L</c> (+ right).</summary>
        public string Crossrange(double metres)
        {
            _format.EntryDistance(System.Math.Abs(metres), _crossrange);
            return double.IsNaN(metres) ? FormattedValue.Unknown : AlertText.WithUnit(_crossrange) + (metres >= 0 ? " R" : " L");
        }

        /// <summary><c>+12.0 km long</c> / <c>−812 m short</c>.</summary>
        public string Miss(double metres)
        {
            _format.EntryDistance(System.Math.Abs(metres), _miss);
            return double.IsNaN(metres) ? FormattedValue.Unknown : (metres >= 0 ? "+" : "−") + AlertText.WithUnit(_miss) + (metres >= 0 ? " long" : " short");
        }

        /// <summary>γ now: <c>−1.23 deg</c>.</summary>
        public string Gamma(double radians)
        {
            _format.FlightPathAngle(radians, _gamma);
            return AlertText.WithUnit(_gamma);
        }

        /// <summary>The CHUTES header word: <c>ARMED</c> or <c>SAFE</c>.</summary>
        public static string Armed(bool armed) => armed ? "ARMED" : "SAFE";

        /// <summary>
        /// One set's row (UX §10.1; S5 T8; gate S5: one line of at most 44 characters): packed and outside its envelope, the condition — armed
        /// <c>DROGUE  auto 7.0 km · safe &lt; 10 kPa, M 0.9</c>, disarmed <c>DROGUE  OUTSIDE - q 22 kPa &gt; 10</c>, and in vacuum the armed line
        /// itself (shown quiet, <see cref="ChuteRowQuiet"/>: no air is not a fault) — and a time only once it is near
        /// (<paramref name="timeShownBelow"/>): <c>DROGUE  safe in 42s · auto 7.0 km</c>; <c>SAFE TO DEPLOY</c>, <c>FILLING 2s</c>,
        /// <c>DEPLOYED  load 64 kN</c>, <c>TORN</c>, <c>CUT</c>. Limits are the set's data (Core's).
        /// </summary>
        public string ChuteRow(in ParachuteSetReadout set, double dynamicPressure, double mach, bool armed, double timeShownBelow)
        {
            string name = set.Name.ToUpperInvariant().PadRight(6);
            switch (set.State)
            {
                case ParachuteCanopyState.Torn:
                    return name + "  TORN";
                case ParachuteCanopyState.Cut:
                    return name + "  CUT";
                case ParachuteCanopyState.Reefed:
                case ParachuteCanopyState.Full:
                    if (set.FillTimeLeft > 0.05)
                    {
                        _format.TimeTo(set.FillTimeLeft, _a);
                        return name + "  FILLING " + _a.Text;
                    }

                    _format.Thrust(set.Load, _a);
                    return name + "  DEPLOYED  load " + AlertText.WithUnit(_a);
            }

            if (set.InsideEnvelope)
            {
                return name + "  SAFE TO DEPLOY";
            }

            string auto = armed ? "auto " + Altitude(set.AutoDeployAltitude) : null;
            if (set.FirstViolation != ParachuteLimit.NoAir && set.TimeToInside > 0 && set.TimeToInside <= timeShownBelow)
            {
                _format.TimeTo(set.TimeToInside, _a);
                return name + "  safe in " + _a.Text + (auto == null ? string.Empty : " · " + auto);
            }

            if (set.FirstViolation == ParachuteLimit.NoAir)
            {
                return name + "  " + (auto == null ? string.Empty : auto + " · ") + Envelope(set);
            }

            return auto == null ? name + "  OUTSIDE - " + Violation(set, dynamicPressure, mach) : name + "  " + auto + " · " + Envelope(set);
        }

        /// <summary>The row reads quiet (tertiary): a packed set outside only because there is no air yet (gate S5).</summary>
        public static bool ChuteRowQuiet(in ParachuteSetReadout set) =>
            set.State == ParachuteCanopyState.Packed && !set.InsideEnvelope && set.FirstViolation == ParachuteLimit.NoAir;

        /// <summary>The envelope in words: <c>safe &lt; 10 kPa, M 0.9</c>.</summary>
        public static string Envelope(in ParachuteSetReadout set)
        {
            ParachuteDeployLimits limits = set.Limits;
            return "safe < " + (limits.MaxDynamicPressure / 1000.0).ToString("0.#", Invariant) + " kPa, M " + limits.MaxMach.ToString("0.0#", Invariant);
        }

        string Altitude(double metres)
        {
            _format.EntryDistance(metres, _c);
            return AlertText.WithUnit(_c);
        }

        /// <summary>The first limit outside now: <c>q 22 kPa &gt; 10</c>, <c>M 1.4 &gt; 0.9</c>, <c>above 10 km</c>, <c>below 2 km</c>, <c>no air</c>.</summary>
        public string Violation(in ParachuteSetReadout set, double dynamicPressure, double mach)
        {
            ParachuteDeployLimits limits = set.Limits;
            switch (set.FirstViolation)
            {
                case ParachuteLimit.DynamicPressure:
                    _format.DynamicPressure(dynamicPressure, _b);
                    return "q " + AlertText.WithUnit(_b).Replace(".0 ", " ") + " > " + (limits.MaxDynamicPressure / 1000.0).ToString("0.#", Invariant);
                case ParachuteLimit.Mach:
                    return "M " + mach.ToString("0.0", Invariant) + " > " + limits.MaxMach.ToString("0.0#", Invariant);
                case ParachuteLimit.AboveBand:
                    _format.Distance(limits.MaxAltitude, _b);
                    return "above " + AlertText.WithUnit(_b);
                case ParachuteLimit.BelowBand:
                    _format.Distance(limits.MinAltitude, _b);
                    return "below " + AlertText.WithUnit(_b);
                case ParachuteLimit.NoAir:
                    return "no air";
                default:
                    return string.Empty;
            }
        }

        /// <summary>The confirmation row (UX §10.1): <c>O again - q 22 kPa: drogues will tear</c>.</summary>
        public string Confirm(in ParachuteSetReadout set, double dynamicPressure, double mach)
        {
            bool tears = set.FirstViolation == ParachuteLimit.DynamicPressure || set.FirstViolation == ParachuteLimit.Mach;
            string plural = set.Name.ToLowerInvariant() + (set.Canopies > 1 ? "s" : string.Empty);
            return "O again - " + Violation(set, dynamicPressure, mach) + (tears ? ": " + plural + " will tear" : ": " + plural + " outside their band");
        }

        /// <summary>The speed block once down: <c>SPLASHDOWN  sink 8.4 m/s</c> / <c>LANDED  sink 3.1 m/s</c>.</summary>
        public string Down(TouchdownReport report)
        {
            _format.Speed(report.SinkRate, _a);
            // Gate B9: the speed block reads `SPLASHDOWN 8.6 m/s` (the sink rate at contact).
            return (report.Surface == Spatium.Core.Terrain.SurfaceKind.Water ? "SPLASHDOWN " : "LANDED ") + AlertText.WithUnit(_a);
        }

        /// <summary>Characters of the PREP list's step column, and of its key column — right-aligned, 8 monospace characters ≈ 56 px (gate S1).</summary>
        public const int PrepStepWidth = 23, PrepKeyWidth = 8;

        /// <summary>
        /// The PREP checklist (UX §8.1) as a passive list: <c>[x]</c> done, <c>[&gt;]</c> the next step, <c>[ ]</c> to come — orient, jettison (the
        /// stage by its label), heat shield forward, chutes armed, each with its key right-aligned in its own column (gate S1: never run
        /// together): <c>[&gt;] jettison S11 RETURN        SPACE</c>.
        /// </summary>
        public static string PrepList(in Spatium.Gameplay.Hud.EntryPrepList prep)
        {
            bool next = true;
            string Line(bool done, string step, string key)
            {
                string mark = done ? "[x]" : next ? "[>]" : "[ ]";
                next &= done;
                return mark + " " + step.PadRight(PrepStepWidth) + key.PadLeft(PrepKeyWidth);
            }

            string stage = string.IsNullOrEmpty(prep.Stage) ? "return stage" : prep.Stage;
            return Line(prep.Oriented, "orient retrograde", "Alt+2") + "\n" + Line(prep.Jettisoned, "jettison " + stage, "SPACE") + "\n"
                   + Line(prep.ShieldForward, "heat shield forward", "auto") + "\n" + Line(prep.Armed, "chutes armed", "Alt+O");
        }

        /// <summary>A position <c>27.31 N 141.20 W</c> (deg).</summary>
        public static string Position(double latitudeDeg, double longitudeDeg) =>
            System.Math.Abs(latitudeDeg).ToString("0.00", Invariant) + (latitudeDeg < 0 ? " S " : " N ")
            + System.Math.Abs(longitudeDeg).ToString("0.00", Invariant) + (longitudeDeg < 0 ? " W" : " E");
    }
}

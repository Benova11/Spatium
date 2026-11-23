using System.Globalization;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The way home's alert words (UX return-and-entry §7.4, §8.2, §10.2, §10.3, §12 — the spec's wording), one table for the entry family
    /// of <see cref="AlertKind"/> and the vehicle-lost line by <see cref="VehicleLoss"/>. Every number is the alert's (Core's); limits that are
    /// whole numbers read whole (<c>capsule limit 9 m/s</c>, <c>limit 12 g</c>).
    /// </summary>
    sealed class EntryAlertText
    {
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        const double G0 = PhysicalConstants.StandardGravity;
        readonly IUnitFormatter _format;
        readonly FormattedValue _a = new FormattedValue(), _b = new FormattedValue(), _c = new FormattedValue();

        public EntryAlertText(IUnitFormatter format)
        {
            _format = format;
        }

        /// <summary>Re-formats the values the alert quotes; true when a shown one changed.</summary>
        public bool Changed(in HudAlert alert)
        {
            switch (alert.Kind)
            {
                case AlertKind.CrewLimitHigh:
                case AlertKind.CrewLimitExceeded:
                    return _format.Gravities(alert.Value, _a) | _format.TimeTo(alert.Value2, _b);
                case AlertKind.MainsHeld:
                    return _format.DynamicPressure(alert.Value, _a) | _format.TimeTo(alert.Value3, _b);
                case AlertKind.StageAttached:
                case AlertKind.SkippedOut:
                    return _format.TimeTo(alert.Kind == AlertKind.SkippedOut ? alert.Value2 : alert.Value, _a) | _format.Kilometres(alert.Value, _b);
                case AlertKind.ShieldOffAirflow:
                case AlertKind.SkipCue:
                    return _format.Degrees(System.Math.Abs(alert.Value), _a);
                case AlertKind.ExitPredicted:
                    return _format.Speed(alert.Value, _a) | _format.TimeTo(alert.Value2, _b);
                case AlertKind.EntryOutsideCorridor:
                    return _format.Degrees(alert.Value, _a) | _format.Degrees(alert.Value2, _b);
                case AlertKind.ReturnPlanned:
                    return _format.TimeTo(alert.Value, _a) | _format.DeltaV(alert.Value2, _b);
                default:
                    return false;
            }
        }

        public string Text(in HudAlert alert)
        {
            string body = " (" + alert.Subject + ")";
            switch (alert.Kind)
            {
                case AlertKind.CrewLimitHigh:
                    return "G " + Gs(alert.Value) + " - above the " + Whole(alert.Value2 / G0) + " g crew limit";
                case AlertKind.CrewLimitExceeded:
                    return "Crew limit exceeded - " + Gs(alert.Value) + " g for " + Seconds(alert.Value2) + " (limit " + Whole(alert.Value3 / G0) + " g)";
                case AlertKind.ChuteTorn:
                    // §10.2's "Main 2 failed" pattern (S5 T8): Core tears a set whole, so the line names the set, the q it met and what is left.
                    return alert.Subject + " failed - torn at q " + Kpa(alert.Value) + " kPa (limit " + Kpa(alert.Value2) + ")"
                           + (alert.Code > 0 ? "; mains still to come" : "; no parachute left");
                case AlertKind.SkipCue:
                    return "Climbing - lift up will skip out; bank to " + _a.Text + " deg";
                case AlertKind.ExitPredicted:
                    return "Leaving the atmosphere at " + AlertText.WithUnit(_a) + (double.IsNaN(alert.Value2) ? " - no return on this path" : " - next entry in " + _b.Text) + body;
                case AlertKind.MainsNotDeployed:
                    _format.Distance(alert.Value, _c);
                    return "Mains not deployed - " + AlertText.WithUnit(_c) + "; deploy now (O)";
                case AlertKind.MainsHeld:
                    return "Mains held - q " + AlertText.WithUnit(_a) + " > " + Kpa(alert.Value2) + " kPa"
                           + (double.IsNaN(alert.Value3) || double.IsInfinity(alert.Value3) ? string.Empty : "; wait " + _b.Text);
                case AlertKind.StageAttached:
                    return alert.Subject + " still attached - entry in " + _a.Text + "; the heat shield is covered. Jettison (SPACE)";
                case AlertKind.EnteringStageAttached:
                    return "Entering with " + alert.Subject + " attached - the shield cannot take the airflow";
                case AlertKind.ShieldOffAirflow:
                    return "Heat shield " + _a.Text + " deg off the airflow - turn retrograde (Alt+2) or engage ENTRY (G)";
                case AlertKind.ChutesDisarmed:
                    return "Parachutes disarmed - arm with Alt+O";
                case AlertKind.SkippedOut:
                    return "Skipped out - Ap " + AlertText.WithUnit(_b) + (double.IsNaN(alert.Value2) ? ", no entry on this path" : ", next entry in " + _a.Text) + body;
                case AlertKind.Splashdown:
                    return Splashdown(in alert, body);
                case AlertKind.ReturnPlanned:
                    // Gate S10: no second return duration (the node panel's RESULT has it); the budget is the mission's TEI line, named.
                    _format.DeltaV(alert.Value3, _c);
                    _format.DeltaV(alert.Value4, _a);
                    string have = alert.Subject.Length > 0 && !double.IsNaN(alert.Value4) ? "; " + alert.Subject + " has " + AlertText.WithUnit(_a) : string.Empty;
                    return alert.Level == AlertLevel.Advisory
                        ? "TEI planned - " + AlertText.WithUnit(_b) + ", TEI budget " + AlertText.WithUnit(_c) + have
                        : "TEI over budget - the cheapest return needs " + AlertText.WithUnit(_b) + ", TEI budget " + AlertText.WithUnit(_c) + have;
                case AlertKind.EntryOutsideCorridor:
                    bool steep = alert.Code == (int)EntryCorridorFit.TooSteep;
                    return "Entry " + _a.Text + " deg - " + (steep ? "too steep" : "too shallow, skips out") + "; the corridor ends at " + _b.Text
                           + " deg. Correct with a mid-course burn";
                default:
                    return string.Empty;
            }
        }

        /// <summary>§10.3: within limits on water or land, or hard against the hull's limit.</summary>
        string Splashdown(in HudAlert alert, string body)
        {
            var outcome = (TouchdownOutcome)(alert.Code / 10);
            var surface = (SurfaceKind)(alert.Code % 10);
            _format.Speed(alert.Value, _a);
            string where = EntryText.Position(alert.Value3 * MathD.RadiansToDegrees, alert.Value4 * MathD.RadiansToDegrees);
            bool water = surface == SurfaceKind.Water;
            if (outcome == TouchdownOutcome.Landed)
            {
                return water
                    ? "Splashdown " + AlertText.WithUnit(_a) + " at " + where + " - ocean, peak " + Gs(alert.Value2) + " g" + body
                    : "Landed on land " + AlertText.WithUnit(_a) + " at " + where + " - capsule limit " + Whole(alert.Value2) + " m/s; within limits" + body;
            }

            return (water ? "Hard splashdown " : "Hard landing on land ") + AlertText.WithUnit(_a) + " - above the " + Whole(alert.Value2) + " m/s capsule limit"
                   + body;
        }

        /// <summary>The vehicle-lost line (§12) by its <see cref="VehicleLoss"/> code.</summary>
        public string Loss(in HudAlert alert) => Loss((VehicleLoss)alert.Code, alert.Value, alert.Value2, alert.Subject);

        /// <summary>The loss line, the one wording for the alert line and the vehicle-lost panel's cause (UX §12, gate B8).</summary>
        public string Loss(VehicleLoss loss, double value, double value2, string subject)
        {
            string body = " (" + subject + ")";
            switch (loss)
            {
                case VehicleLoss.BurnThrough:
                    _format.Kilometres(value2, _b);
                    return "Heat shield burn-through - bondline " + Whole(value) + " K exceeded at " + AlertText.WithUnit(_b) + body;
                case VehicleLoss.BurnedUpApexFirst:
                    _format.Kilometres(value, _b);
                    _format.Degrees(value2, _a);
                    return "Capsule entered apex-first - heat shield " + AlertText.WithUnit(_a) + " off the airflow; burned up at " + AlertText.WithUnit(_b) + body;
                case VehicleLoss.BurnedUp:
                    _format.Kilometres(value, _b);
                    return "Burned up in the air at " + AlertText.WithUnit(_b) + body;
                case VehicleLoss.HullImpact:
                    _format.Speed(value, _a);
                    return "Ground impact at " + AlertText.WithUnit(_a) + " - capsule limit " + Whole(value2) + " m/s" + body;
                default:
                    _format.DeltaV(value, _a);
                    return "Vehicle destroyed - surface impact at " + AlertText.WithUnit(_a) + body;
            }
        }

        static string Gs(double metresPerSecondSquared) => (metresPerSecondSquared / G0).ToString("0.0", Invariant);

        static string Kpa(double pascals) => (pascals / 1000.0).ToString("0.#", Invariant);

        static string Whole(double value) => double.IsNaN(value) ? FormattedValue.Unknown : value.ToString("0.#", Invariant);

        static string Seconds(double seconds) => System.Math.Round(seconds).ToString("0", Invariant) + "s";
    }
}

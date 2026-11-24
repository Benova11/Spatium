using Spatium.Core.Flight;
using Spatium.Core.Power;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The living vehicle's alert words (UX living-vehicle §4 refusals, §5.2–§5.5): the family's part of the alert table (<see cref="AlertText"/>),
    /// one wording per kind and code, numbers through the one formatter, rebuilt only when a shown value changes at display precision. ≤ 72
    /// characters; the level word and shape come with the line.
    /// </summary>
    public sealed class SystemsAlertText
    {
        static readonly string[] SupplyNames = { "Oxygen", "Water", "LiOH" };
        static readonly string[] ServiceNames = { "Service oxygen", "Service water", "Service LiOH" };
        static readonly string[] FamilyNames = { "Solar wings", "High-gain antenna" };

        readonly IUnitFormatter _format;
        readonly FormattedValue _a = new FormattedValue(), _b = new FormattedValue(), _c = new FormattedValue(), _d = new FormattedValue();

        public SystemsAlertText(IUnitFormatter format)
        {
            _format = format;
        }

        /// <summary>True for the kinds this table words.</summary>
        public static bool Words(AlertKind kind) => kind >= AlertKind.BatteryLow && kind <= AlertKind.SignalChange;

        /// <summary>Formats the alert's numbers; true when one of them changed at display precision.</summary>
        public bool Changed(in HudAlert a)
        {
            switch (a.Kind)
            {
                case AlertKind.BatteryLow:
                    return _format.TimeToShort(a.Value, _a) | Detail(in a);
                case AlertKind.BusDead:
                case AlertKind.BusRestored:
                    return _format.Percent(a.Value, _a);
                case AlertKind.AppendageLost:
                    return _format.Gravities(a.Value, _a) | _format.Power(a.Value2, _b);
                case AlertKind.DeployRefused:
                    return _format.Gravities(a.Value, _a) | _format.Gravities(a.Value2, _b);
                case AlertKind.ConsumableLow:
                    return _format.TimeToShort(a.Value, _a) | (a.Code == 1 ? _format.TimeToShort(a.Value2, _b) : _format.PartialPressure(a.Value2 * 3600.0, _b));
                case AlertKind.FoodLow:
                    return _format.TimeToShort(a.Value, _a);
                case AlertKind.RemovalStopped:
                    return _format.PartialPressure(a.Value * 3600.0, _a);
                case AlertKind.CabinCarbonDioxide:
                case AlertKind.CabinOxygenLow:
                    return _format.PartialPressure(a.Value, _a) | _format.TimeToShort(a.Value2, _b) | _format.PartialPressure(a.Value3, _c);
                case AlertKind.SupplyExhausted:
                    return a.Code == 0
                        ? _format.PartialPressure(a.Value, _a) | _format.PartialPressure(a.Value2 * 3600.0, _b)
                        : _format.TimeToShort(a.Value, _a) | _format.TimeToShort(a.Value2, _b);
                case AlertKind.CrewImpaired:
                    return _format.TimeToShort(a.Value, _a) | _format.TimeToShort(a.Value2, _b);
                case AlertKind.ReserveOpened:
                    return _format.Consumable(a.Value, _a) | _format.TimeToShort(a.Value2, _b);
                case AlertKind.RcsLow:
                    return _format.Percent(a.Value, _a) | _format.Consumable(a.Value2, _b) | _format.TimeToShort(a.Value3, _c) | _format.PropellantRate(a.Value4, _d);
                case AlertKind.DeadBandChanged:
                    return _format.DeadBand(a.Value, _a) | _format.PropellantRate(a.Value2, _b) | _format.DeadBand(a.Value3, _c) | _format.PropellantRate(a.Value4, _d);
                case AlertKind.DeadBandEmpties:
                    return _format.TimeToShort(a.Value, _a) | _format.TimeToShort(a.Value2, _b) | _format.DeadBand(a.Value3, _c);
                case AlertKind.SignalChange:
                    return a.Code == 2 ? _format.LightTime(a.Value, _a) : _format.TimeToShort(a.Value, _a);
                default:
                    return false;
            }
        }

        /// <summary>The line for <paramref name="a"/> with the numbers <see cref="Changed"/> formatted.</summary>
        public string Text(in HudAlert a)
        {
            switch (a.Kind)
            {
                case AlertKind.BatteryLow:
                    return Battery(in a);
                case AlertKind.BusDead:
                    return "Bus dead - battery " + _a.Text + "%; RCS, engines, programs, comms off";
                case AlertKind.BusRestored:
                    return "Bus restored at " + _a.Text + "% - RCS and programs available, plans kept";
                case AlertKind.AppendageLost:
                    return a.Code == 0
                        ? "Solar wing torn off at " + With(_a) + " - generation now " + With(_b)
                        : "High-gain antenna torn off at " + With(_a) + " - omni only";
                case AlertKind.DeployRefused:
                    return Refusal(in a);
                case AlertKind.ConsumableLow:
                    return Consumable(in a);
                case AlertKind.FoodLow:
                    return "Food runs out in " + _a.Text + " - no effect for weeks";
                case AlertKind.RemovalStopped:
                    return "CO2 removal stopped - " + (a.Code == 0 ? "bus dead" : "LiOH exhausted") + "; cabin CO2 rising " + _a.Text + " kPa an hour";
                case AlertKind.CabinCarbonDioxide:
                    return a.Code <= 0 ? "Cabin CO2 " + _a.Text + " kPa - symptoms; crew incapacitated at " + _c.Text + " in " + _b.Text
                        : a.Code == 1 ? "Cabin CO2 " + _a.Text + " kPa - crew impaired; incapacitated in " + _b.Text
                        : "Cabin CO2 " + _a.Text + " kPa - severe; crew incapacitated in " + _b.Text;
                case AlertKind.CabinOxygenLow:
                    return "Cabin O2 " + _a.Text + " kPa - crew impaired; incapacitated in " + _b.Text;
                case AlertKind.SupplyExhausted:
                    return a.Code == 0
                        ? "Oxygen supply empty - cabin O2 " + _a.Text + " kPa, falling " + _b.Text + " kPa an hour"
                        : "Water supply empty - crew impaired in " + _a.Text + ", lost in " + _b.Text;
                case AlertKind.CrewImpaired:
                    return "No water for " + _b.Text + " - crew impaired; lost in " + _a.Text;
                case AlertKind.ReserveOpened:
                    return Pick(ServiceNames, a.Code) + " empty - capsule reserve opened, " + With(_a) + " (" + _b.Text + ")";
                case AlertKind.RcsLow:
                    return a.Code == 2 ? a.Subject + " RCS empty - no attitude control; holds released"
                        : a.Code == 1 ? a.Subject + " RCS " + _a.Text + "% - " + With(_b) + "; holds stop when it is empty"
                        : a.Code == 3 ? a.Subject + " RCS " + _a.Text + "% - " + With(_b) + "; bank control will run short"
                        : a.Subject + " RCS " + _a.Text + "% - " + With(_b) + ", " + _c.Text + " at " + With(_d);
                case AlertKind.DeadBandChanged:
                    return "Dead-band " + With(_a) + " - " + With(_b) + " from " + a.Subject + " (" + With(_c) + ": " + _d.Text + ")";
                case AlertKind.DeadBandEmpties:
                    return "Dead-band " + With(_c) + " empties " + a.Subject + " RCS in " + _a.Text + " - EI in " + _b.Text;
                case AlertKind.SignalChange:
                    return a.Code == 0 ? "Loss of signal - Earth behind the " + a.Subject + "; AOS in " + _a.Text
                        : a.Code == 1 ? "Link none - DSN out of view; AOS in " + _a.Text
                        : "Signal acquired - " + a.Subject + ", light time " + With(_a);
                default:
                    return string.Empty;
            }
        }

        bool Detail(in HudAlert a)
        {
            if (a.Code >= SystemsConditionAlerts.StowedCodeBase)
            {
                return _format.TimeToShort(a.Value2, _b);
            }

            switch ((PowerShortfall)a.Code)
            {
                case PowerShortfall.WingsEdgeOn: return _format.Degrees(a.Value2, _b);
                case PowerShortfall.LoadAboveGeneration: return _format.Power(a.Value2, _b) | _format.Power(a.Value3, _c);
                case PowerShortfall.BatteryAlone: return _format.TimeToShort(a.Value2, _b);
                default: return false;
            }
        }

        /// <summary>UX §5.2: the time to the bus's death and its cause (a warning under the short lead names what follows).</summary>
        string Battery(in HudAlert a)
        {
            if (a.Level == AlertLevel.Warning)
            {
                return "Battery empty in " + _a.Text + " - then no RCS, engines or CO2 removal";
            }

            if (a.Code >= SystemsConditionAlerts.StowedCodeBase)
            {
                // Gate S6 B2: stowed by plan, and the bus drops before the phase ends plus the grace — deploy them once it is over.
                string phase = SystemsText.StowedFor((StowedPhase)(a.Code - SystemsConditionAlerts.StowedCodeBase));
                return _b.Text == FormattedValue.Unknown
                    ? "Battery empty in " + _a.Text + " - wings stowed " + phase + "; deploy at cut-off (Alt+U)"
                    : "Battery empty in " + _a.Text + " - wings stowed " + phase + "; deploy at cut-off in " + _b.Text;
            }

            if (a.Code == SystemsConditionAlerts.LandedStowedCode)
            {
                // UX gate S6 re-run C1: on the surface with no lift-off ahead — deploy them, and stow them again before lift-off.
                return "Battery empty in " + _a.Text + " - solar wings stowed; deploy them (Alt+U), stow before lift-off";
            }

            switch ((PowerShortfall)a.Code)
            {
                case PowerShortfall.WingsStowed:
                    return "Battery empty in " + _a.Text + " - solar wings stowed; deploy them (Alt+U)";
                case PowerShortfall.WingsEdgeOn:
                    return "Battery empty in " + _a.Text + " - Sun " + _b.Text + " deg off the wings; turn across it";
                case PowerShortfall.LoadAboveGeneration:
                    return "Battery empty in " + _a.Text + " - load " + With(_b) + ", wings give " + With(_c);
                case PowerShortfall.BatteryAlone:
                    return _b.Text == FormattedValue.Unknown
                        ? "Capsule battery empty in " + _a.Text + " - no wings"
                        : "Capsule battery empty in " + _a.Text + " - no wings; entry in " + _b.Text;
                default:
                    return "Battery empty in " + _a.Text;
            }
        }

        /// <summary>UX §4: <c>Solar wings stay stowed - 0.88 g above their 0.5 g limit</c>, <c>Solar wings cannot move - no power (bus dead)</c>.</summary>
        string Refusal(in HudAlert a)
        {
            string family = Pick(FamilyNames, a.Code / 10);
            switch ((DeployRefusal)(a.Code % 10))
            {
                case DeployRefusal.NoPower:
                    return family + " cannot move - no power (bus dead)";
                case DeployRefusal.Enclosed:
                    return family + " stay stowed - inside the shroud";
                case DeployRefusal.OverLoadLimit:
                    return family + " stay stowed - " + With(_a) + " above " + (a.Code / 10 == 0 ? "their " : "its ") + With(_b) + " limit";
                default:
                    return family + " cannot move";
            }
        }

        /// <summary>UX §5.3: <c>LiOH runs out in 23h 10m - CO2 then rises 0.6 kPa an hour</c> and its siblings.</summary>
        string Consumable(in HudAlert a)
        {
            switch (a.Code)
            {
                case 0: return "Oxygen runs out in " + _a.Text + " - cabin O2 then falls " + _b.Text + " kPa an hour";
                case 1: return "Water runs out in " + _a.Text + " - crew impaired " + _b.Text + " later";
                case 2: return "LiOH runs out in " + _a.Text + " - CO2 then rises " + _b.Text + " kPa an hour";
                default: return Pick(SupplyNames, a.Code) + " runs out in " + _a.Text;
            }
        }

        static string Pick(string[] names, int index) => index >= 0 && index < names.Length ? names[index] : string.Empty;

        static string With(FormattedValue value) => AlertText.WithUnit(value);
    }
}

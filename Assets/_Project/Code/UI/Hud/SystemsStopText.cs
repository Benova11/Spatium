using Spatium.Core.VehicleSystems;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// A resource warp stop's words (UX living-vehicle §3 the <c>stop:</c> clause and §7 the reason under the ladder): one phrase per consequence —
    /// <c>battery empty</c>, <c>bus restart</c>, <c>LiOH empty</c>, <c>O2 supply empty</c>, <c>water empty</c>, <c>CO2 2.0 kPa</c>, <c>cabin O2 15 kPa</c>,
    /// <c>S11 RETURN RCS 25%</c>. Allocates only when called (on change).
    /// </summary>
    public sealed class SystemsStopText
    {
        readonly IUnitFormatter _format;
        readonly FormattedValue _value = new FormattedValue(), _time = new FormattedValue();

        public SystemsStopText(IUnitFormatter format)
        {
            _format = format;
        }

        /// <summary>The consequence a stop is for (a lead's subject), the event's numbers where the phrase quotes them.</summary>
        public string Phrase(in VehicleSystemEvent reason, string host)
        {
            VehicleSystemEventKind kind = reason.Kind == VehicleSystemEventKind.ConsequenceAhead ? reason.Subject : reason.Kind;
            bool lead = reason.Kind == VehicleSystemEventKind.ConsequenceAhead;
            switch (kind)
            {
                case VehicleSystemEventKind.BusDead: return "battery empty";
                case VehicleSystemEventKind.BusRestored: return "bus restart";
                case VehicleSystemEventKind.LithiumHydroxideExhausted: return "LiOH empty";
                case VehicleSystemEventKind.OxygenSupplyExhausted: return "O2 supply empty";
                case VehicleSystemEventKind.WaterExhausted: return "water empty";
                case VehicleSystemEventKind.FoodExhausted: return "food empty";
                case VehicleSystemEventKind.CarbonDioxideLevel:
                    _format.PartialPressure(reason.Value, _value);
                    return lead ? "cabin CO2 level" : "cabin CO2 " + AlertText.WithUnit(_value);
                case VehicleSystemEventKind.CabinOxygenLow:
                    _format.PartialPressure(reason.Value, _value);
                    return lead ? "cabin O2 low" : "cabin O2 " + AlertText.WithUnit(_value);
                case VehicleSystemEventKind.CrewImpaired: return "crew impaired";
                case VehicleSystemEventKind.CrewLost: return "crew incapacitated";
                case VehicleSystemEventKind.CarbonDioxideRemovalStopped: return "CO2 removal stops";
                case VehicleSystemEventKind.ReserveOpened: return "capsule reserve opens";
                case VehicleSystemEventKind.AppendageLost: return "appendage torn off";
                case VehicleSystemEventKind.RcsLow:
                    _format.Percent(reason.Value, _value);
                    return host + " RCS " + _value.Text + "%";
                case VehicleSystemEventKind.RcsEmpty: return host + " RCS empty";
                default: return "systems";
            }
        }

        /// <summary><c>warp stopped - battery empty in 1h 00m</c> (a lead), <c>warp stopped - cabin CO2 2.0 kPa</c> (the event).</summary>
        public string Stopped(in VehicleSystemEvent reason, string host)
        {
            string phrase = Phrase(in reason, host);
            if (reason.Kind != VehicleSystemEventKind.ConsequenceAhead)
            {
                return "warp stopped - " + phrase;
            }

            _format.TimeToShort(reason.Value, _time);
            return "warp stopped - " + phrase + " in " + _time.Text;
        }

        /// <summary>The <c>stop:</c> clause's time: to the consequence itself (a lead's subject lies its lead later), s from <paramref name="now"/>.</summary>
        public static double TimeToConsequence(in SystemStop stop, double now) =>
            stop.Time - now + (stop.Reason.Kind == VehicleSystemEventKind.ConsequenceAhead ? stop.Reason.Value : 0);
    }
}

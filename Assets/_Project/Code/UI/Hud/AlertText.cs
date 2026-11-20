using Spatium.Gameplay.Hud;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// Words for alerts (UX spec §2.5): the one table that turns an <see cref="AlertKind"/> and its values into the line's
    /// text, each naming the physical cause, unit and body. Rebuilds the string only when the alert or a quoted
    /// (formatted) value changes.
    /// </summary>
    public sealed class AlertText
    {
        static readonly string[] LevelWords = { "ADVISORY", "CAUTION", "WARNING" };
        static readonly string[] LevelClasses = { "alert-line--advisory", "alert-line--caution", "alert-line--warning" };

        readonly IUnitFormatter _format;
        readonly FormattedValue _first = new FormattedValue();
        readonly FormattedValue _second = new FormattedValue();
        readonly WarpLimitText _warpReason;
        int _serial = -1;

        public AlertText(IUnitFormatter format)
        {
            _format = format;
            _warpReason = new WarpLimitText(format);
        }

        public string Text { get; private set; } = string.Empty;

        public static string LevelWord(AlertLevel level) => LevelWords[(int)level];

        public static string LevelClass(AlertLevel level) => LevelClasses[(int)level];

        /// <summary>The value with the unit the formatter chose ("12.4 km"); the bare dash when the value is unknown.</summary>
        internal static string WithUnit(FormattedValue value) => value.Unit.Length == 0 ? value.Text : value.Text + " " + value.Unit;

        public static int LevelCount => LevelClasses.Length;

        public static string LevelClassAt(int index) => LevelClasses[index];

        /// <summary>Updates <see cref="Text"/> for <paramref name="alert"/>; true when it changed.</summary>
        public bool Update(in HudAlert alert)
        {
            bool changed = alert.Serial != _serial;
            _serial = alert.Serial;
            switch (alert.Kind)
            {
                case AlertKind.ImpactPredicted:
                    changed |= _format.Kilometres(alert.Value, _first);
                    changed |= _format.TimeTo(alert.Value2, _second);
                    if (changed) Text = "Periapsis " + WithUnit(_first) + " - surface impact in " + _second.Text + " (" + alert.Subject + ")";
                    break;
                case AlertKind.PeriapsisInAtmosphere:
                    changed |= _format.Kilometres(alert.Value, _first);
                    if (changed) Text = "Periapsis " + WithUnit(_first) + " - inside the atmosphere (" + alert.Subject + ")";
                    break;
                case AlertKind.PropellantDepleted:
                    changed |= _format.Thrust(alert.Value, _first);
                    if (changed) Text = alert.Subject + " propellant depleted - thrust " + WithUnit(_first);
                    break;
                case AlertKind.WarpLimited:
                    changed |= _warpReason.Update((Spatium.Core.Simulation.WarpLimitReason)alert.Code, alert.Subject, alert.Value2);
                    if (changed)
                    {
                        string rate = _format.WarpRung(alert.Value);
                        Text = _warpReason.Text.Length == 0 ? "Warp limited to " + rate + "x" : "Warp limited to " + rate + "x - " + _warpReason.Text;
                    }

                    break;
                case AlertKind.AscentEngaged:
                    if (changed) Text = "Ascent program engaged";
                    break;
                case AlertKind.AscentComplete:
                    changed |= _format.Kilometres(alert.Value, _first);
                    changed |= _format.Kilometres(alert.Value2, _second);
                    if (changed) Text = "Ascent program complete - orbit Ap " + WithUnit(_first) + " / Pe " + WithUnit(_second) + " (" + alert.Subject + ")";
                    break;
                case AlertKind.AscentDisengaged:
                    if (changed) Text = "Ascent program disengaged - manual control";
                    break;
                case AlertKind.SphereOfInfluenceEntered:
                    if (changed) Text = "Entered " + alert.Subject + " sphere of influence - orbit now relative to " + alert.Subject;
                    break;
                case AlertKind.SphereOfInfluenceLeft:
                    if (changed) Text = "Left " + alert.Subject2 + " sphere of influence - orbit now relative to " + alert.Subject;
                    break;
                case AlertKind.VehicleDestroyed:
                    changed |= _format.DeltaV(alert.Value, _first);
                    if (changed) Text = "Vehicle destroyed - surface impact at " + WithUnit(_first) + " (" + alert.Subject + ")";
                    break;
                case AlertKind.SpeedFrameSwitched:
                    if (changed)
                    {
                        Text = alert.Subject == "SRF"
                            ? "Speed and markers now SRF - relative to the surface (" + alert.Subject2 + ")"
                            : "Speed and markers now ORB - inertial (" + alert.Subject2 + ")";
                    }

                    break;
            }

            return changed;
        }
    }
}

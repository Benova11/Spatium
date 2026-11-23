using Spatium.Core.Simulation;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// Words for why warp is limited (UX spec §4): the one table shared by the ladder's reason line and the
    /// "Warp limited to …" advisory. Rebuilds its string only when the reason, body or quoted altitude changes.
    /// </summary>
    public sealed class WarpLimitText
    {
        readonly IUnitFormatter _format;
        readonly FormattedValue _altitude = new FormattedValue();
        WarpLimitReason _reason = (WarpLimitReason)(-1);
        string _body;
        string _vehicle = string.Empty;

        public WarpLimitText(IUnitFormatter format)
        {
            _format = format;
        }

        /// <summary>e.g. <c>engine firing</c>, <c>in the atmosphere (Earth)</c>, <c>38 km above the Moon</c>; empty for none.</summary>
        public string Text { get; private set; } = string.Empty;

        /// <summary>Updates <see cref="Text"/>; true when it changed.</summary>
        public bool Update(WarpLimitReason reason, string body, double altitude) => Update(reason, body, altitude, string.Empty);

        /// <summary>
        /// As <see cref="Update(WarpLimitReason, string, double)"/>, the reason belonging to another vehicle named
        /// <paramref name="vehicle"/> (empty: the active one): <c>LV-9 debris in the atmosphere (Earth)</c> (review N4).
        /// </summary>
        public bool Update(WarpLimitReason reason, string body, double altitude, string vehicle)
        {
            bool changed = reason != _reason || !ReferenceEquals(body, _body) || !ReferenceEquals(vehicle, _vehicle);
            _vehicle = vehicle;
            if (reason == WarpLimitReason.NearSurface)
            {
                changed |= _format.Kilometres(altitude, _altitude);
            }

            if (!changed)
            {
                return false;
            }

            _reason = reason;
            _body = body;
            switch (reason)
            {
                case WarpLimitReason.EngineFiring:
                    Text = "engine firing";
                    break;
                case WarpLimitReason.InAtmosphere:
                    Text = "in the atmosphere (" + body + ")";
                    break;
                case WarpLimitReason.NearSurface:
                    Text = AlertText.WithUnit(_altitude) + " above the " + body;
                    break;
                case WarpLimitReason.Turning:
                    Text = "turning to the held attitude";
                    break;
                case WarpLimitReason.PilotInput:
                    Text = "pilot input";
                    break;
                case WarpLimitReason.Landing:
                    Text = "landing - real time";
                    break;
                // UX living-vehicle §7: the motion is seen at physics warp.
                case WarpLimitReason.WingsDeploying:
                    Text = "solar wings deploying";
                    break;
                case WarpLimitReason.WingsStowing:
                    Text = "solar wings stowing";
                    break;
                case WarpLimitReason.AntennaDeploying:
                    Text = "high-gain antenna deploying";
                    break;
                case WarpLimitReason.AntennaStowing:
                    Text = "high-gain antenna stowing";
                    break;
                default:
                    Text = string.Empty;
                    break;
            }

            if (Text.Length > 0 && !string.IsNullOrEmpty(vehicle))
            {
                Text = vehicle + " " + Text;
            }

            return true;
        }
    }
}

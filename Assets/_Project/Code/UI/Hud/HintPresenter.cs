using System.Globalization;
using Spatium.Core.Math;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>The hint line (UX return-and-entry §14): <see cref="IHintFeed"/>'s hint in <see cref="HintText"/>'s words, rebuilt on change.</summary>
    public sealed class HintPresenter : IFramePresenter
    {
        readonly EntryHudView _view;
        readonly IHintFeed _hints;
        readonly HintText _text;
        HintKind _last = (HintKind)(-1);

        public HintPresenter(EntryHudView view, IHintFeed hints, IUnitFormatter format)
        {
            _view = view;
            _hints = hints;
            _text = new HintText(format);
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind() || _hints.Current == _last)
            {
                return;
            }

            _last = _hints.Current;
            bool shown = _last != HintKind.None;
            _view.SetRegionClass(EntryHudRegion.Hint, "hint-line--none", !shown);
            if (shown)
            {
                _view.SetText(EntryHudText.Hint, _text.Words(_last, _hints.Value, _hints.Value2, _hints.Value3, _hints.Body));
            }
        }
    }

    /// <summary>
    /// The hints' words (UX return-and-entry §14; living vehicle §13), the one table: the numbers and bodies Core's (the corridor's target, the
    /// drogues' limits, the shadow's body, the dead-band costs, the CO2 rise, the recovery wait), the systems ones through the one formatter.
    /// </summary>
    public sealed class HintText
    {
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        readonly IUnitFormatter _format;
        readonly FormattedValue _a = new FormattedValue(), _b = new FormattedValue(), _c = new FormattedValue();

        public HintText(IUnitFormatter format)
        {
            _format = format;
        }

        public string Words(HintKind kind, double value, double value2, double value3, string body)
        {
            string target = double.IsNaN(value) ? "the target" : (value * MathD.RadiansToDegrees).ToString("0.0", Invariant).Replace("-", "−") + " deg";
            switch (kind)
            {
                case HintKind.FirstLanded: return "The Sun climbs about 12 deg a day here. Earth stays almost fixed in the sky.";
                case HintKind.FirstReturnNode: return "Each lunar orbit you wait, Earth turns about 30 deg under the return. Use +1 orbit to choose the ocean.";
                case HintKind.FirstCorridorGauge: return "Entry angle: too shallow skips back to space, too steep crushes. Aim for " + target + ".";
                case HintKind.FirstReturnCoast: return "Entry angle drifts with small errors. A burn of a few m/s a day out puts it back on " + target + ".";
                case HintKind.EntryPrep: return "Jettison the return stage, then turn the heat shield into the airflow.";
                case HintKind.Capture: return "The capsule flies with lift. Rolling it moves the lift up, down or sideways.";
                case HintKind.SkipCue: return "Lift up while climbing will carry you out of the air. Roll the lift down.";
                case HintKind.Pad:
                    return value > 0 ? "G engages ASCENT. SPACE lights the engines. ; warps to the launch window." : "G engages ASCENT. SPACE lights the engines.";
                case HintKind.DrogueSafe:
                    return "Drogues open below Mach " + value.ToString("0.0#", Invariant) + " and " + (value2 / 1000).ToString("0.#", Invariant)
                           + " kPa. Faster, they tear.";
                case HintKind.WingsStowed: return "Solar wings stay stowed under load. Deploy them now (Alt+U); the battery lasts hours.";
                case HintKind.FirstShadow:
                    return "In the " + body + "'s shadow the wings give nothing. The battery carries the load until sunrise.";
                case HintKind.FirstLosBehindBody: return "No line to Earth behind the " + body + ". The crew flies on; nothing on board needs the ground.";
                case HintKind.FirstDeadBand:
                    _format.DeadBand(value, _a);
                    _format.Count(System.Math.Round(value2), _b);
                    _format.DeadBand(value3, _c);
                    return "A tighter dead-band holds attitude closer and fires more often: " + AlertText.WithUnit(_a) + " costs " + _b.Text + " times "
                           + AlertText.WithUnit(_c) + ".";
                case HintKind.LandedWingsLow: return "The Sun is low. Wings along its direction see little; land with them across it.";
                case HintKind.CarbonDioxideRemovalStopped:
                    _format.PartialPressure(value * 3600.0, _a);
                    return "Without fans or LiOH, CO2 builds up about " + AlertText.WithUnit(_a) + " an hour. It is the first limit, not oxygen.";
                case HintKind.FirstAutosave: return "F5 saves, F9 loads the latest save. Esc lists every save.";
                case HintKind.EarlyJettison:
                    _format.TimeToShort(value, _a);
                    return "The capsule has no wings. On its battery alone it lasts about " + _a.Text + ".";
                default: return string.Empty;
            }
        }
    }
}

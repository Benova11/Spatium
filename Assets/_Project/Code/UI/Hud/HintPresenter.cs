using System.Globalization;
using Spatium.Core.Math;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;

namespace Spatium.UI.Hud
{
    /// <summary>The hint line (UX return-and-entry §14): <see cref="IHintFeed"/>'s hint in <see cref="HintText"/>'s words, rebuilt on change.</summary>
    public sealed class HintPresenter : IFramePresenter
    {
        readonly EntryHudView _view;
        readonly IHintFeed _hints;
        HintKind _last = (HintKind)(-1);

        public HintPresenter(EntryHudView view, IHintFeed hints)
        {
            _view = view;
            _hints = hints;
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
                _view.SetText(EntryHudText.Hint, HintText.Words(_last, _hints.Value, _hints.Value2, _hints.Body));
            }
        }
    }

    /// <summary>The hints' words (UX return-and-entry §14; living vehicle §13), the one table: the numbers and bodies Core's (the corridor's target, the drogues' limits, the shadow's body).</summary>
    public static class HintText
    {
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        public static string Words(HintKind kind, double value, double value2, string body)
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
                case HintKind.FirstDeadBand: return "A tighter dead-band holds attitude closer and fires more often: 0.1 deg costs 20 times 2 deg.";
                case HintKind.LandedWingsLow: return "The Sun is low. Wings along its direction see little; land with them across it.";
                case HintKind.CarbonDioxideRemovalStopped: return "Without fans or LiOH, CO2 builds up about 0.6 kPa an hour. It is the first limit, not oxygen.";
                default: return string.Empty;
            }
        }
    }
}

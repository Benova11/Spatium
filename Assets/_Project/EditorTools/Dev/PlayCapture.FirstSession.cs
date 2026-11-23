using System.Collections.Generic;
using System.Globalization;
using Spatium.Core.Bodies;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Vehicles;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// <c>pad_mission</c> (S6 T1, the UX gate's first 30 seconds): the entry screen's mission — LV-9 on the pad targeted at the Moon — with
    /// the WINDOW block in place of the ORBIT dashes, the clock <c>PAD · T− …</c> and the pad hint; the hint gone 20 s later; <c>;</c>
    /// (the WINDOW block's button) warping to the window; then ASCENT, the clock switching to <c>T+</c>. Log lines carry the pad model's
    /// numbers and the hint shown at each frame.
    /// </summary>
    static partial class PlayCapture
    {
        static void PadMission(List<Step> steps)
        {
            void At(double t, System.Action<Context> action) => steps.Add(new Step { At = t, Do = action });

            At(0.1, c =>
            {
                IObjectResolver root = c.Container;
                root.Resolve<IStockVehicles>().TryGet(root.Resolve<GameFlowConfig>().MissionVehicleId, out StockVehicle lv9);
                FlyRequest(c, root.Resolve<IFlowRequests>().MissionFlight(lv9, new BodyId(root.Resolve<GameFlowConfig>().MissionTargetBody)));
                Debug.Log("PlayCapture: pad_mission flight requested (target " + root.Resolve<GameFlowConfig>().MissionTargetBody + ").");
            });
            At(0.3, c => c.Camera.SetOrbit(125f, 6f, 520f));
            At(2.0, c => LogPad(c, "pad"));
            At(2.0, c => Capture(c, "01_pad_window_clock_hint"));
            At(12.0, c => LogPad(c, "pad +10 s"));
            At(12.0, c => Capture(c, "02_pad_hint_at_10s"));
            At(23.0, c => LogPad(c, "pad +21 s"));
            At(23.0, c => Capture(c, "03_pad_hint_gone_after_20s"));
            At(23.2, c => Debug.Log("PlayCapture: pad_mission ; engaged " + c.Container.Resolve<IWarpToEvent>().Engage()));
            At(30.0, c => Capture(c, "04_warping_to_window"));
            At(45.0, c => LogPad(c, "after ;"));
            At(45.0, c => Capture(c, "05_at_the_window"));
            At(45.5, c => c.Autopilot.EngageAscent());
            At(56.0, c => LogPad(c, "lift-off"));
            At(56.0, c => Capture(c, "06_liftoff_clock_t_plus"));
        }

        static void LogPad(Context c, string label)
        {
            IPadWindowModel pad = c.Container.Resolve<IPadWindowModel>();
            IHintFeed hints = c.Container.Resolve<IHintFeed>();
            Debug.Log($"PlayCapture: pad_mission {label}: on pad {pad.OnPad}, window {pad.HasWindow} {pad.TargetName} in " +
                      $"{(pad.TimeToWindow / 3600.0).ToString("F3", CultureInfo.InvariantCulture)} h, plane " +
                      $"{(pad.Window.Inclination * 180.0 / System.Math.PI).ToString("F2", CultureInfo.InvariantCulture)} deg, hint {hints.Current}");
        }
    }
}

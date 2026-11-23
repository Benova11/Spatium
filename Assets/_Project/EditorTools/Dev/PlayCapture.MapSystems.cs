using System;
using System.Collections.Generic;
using Spatium.Core.Planning;
using Spatium.Core.VehicleSystems;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// <c>map_systems</c> (S6 T6; UX living-vehicle §3): the lander stack in a 100 km lunar orbit (<see cref="LunarOrbitStart"/>, its deorbit node
    /// removed), the map on the vehicle — the shadow rail inside the path, the LOS rail outside, the entry/exit and LOS/AOS marks with the next of
    /// each labelled, the ORBIT header's TRACKED / ONBOARD; then a node placed in the middle of the next shadow arc (a 20 m/s raise) — the rails on
    /// the planned path and the node panel's <c>Ignition in … - flown on board</c> row with the engage-by row inside the panel; then warp past the
    /// far side (ONBOARD in LOS). Each frame logs Core's spans beside the brief's 46.5 of 117.8 min.
    /// </summary>
    static partial class PlayCapture
    {
        static int s_mapSystemsNode;

        static void MapSystems(List<Step> steps)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });

            At(0.1, c => FlyRequest(c, LunarOrbitStart.Request(c.Container)));
            At(0.6, c =>
            {
                Commands(c).DeleteNode(LunarOrbitStart.DeorbitNode);
                c.View.SetMapOpen(true);
                c.Container.Resolve<IMapFocus>().FocusVehicle();
                c.View.SetMapViewDistance(9e6);
            });
            At(2.5, c => { Capture(c, "01_llo_rails"); LogSpans(c, "current orbit"); });
            At(2.6, c =>
            {
                // A node in the middle of the next shadow arc (the arc the map searched): its ignition falls in shadow (and LOS when they overlap).
                IReadOnlyList<SystemsSpan> spans = c.Container.Resolve<IMapSystemsSpans>().Plan;
                double at = c.Universe.Time + 1800.0;
                for (int i = 0; i < spans.Count; i++)
                {
                    if (spans[i].Kind == SystemsSpanKind.Shadow && !spans[i].CutStart)
                    {
                        at = 0.5 * (spans[i].Start + spans[i].End);
                        break;
                    }
                }

                IPlanningCommands commands = Commands(c);
                int node = s_mapSystemsNode = commands.AddNode(at).NodeId;
                commands.SetComponents(node, 20.0, 0, 0);
                commands.SelectNode(node);
                Debug.Log($"PlayCapture: map_systems node {node} at T+{at - c.Universe.Time:F0} s (+20 m/s prograde)");
            });
            At(4.5, c => { Capture(c, "02_node_in_shadow"); LogSpans(c, "with the node"); });
            At(4.6, c => c.View.SetMapViewDistance(1.6e7));
            At(5.5, c => Capture(c, "03_planned_path_wide"));
            At(5.6, c =>
            {
                // The node off again (warp would stop at it): the current orbit's rails as the arcs pass.
                Commands(c).DeleteNode(s_mapSystemsNode);
                c.View.SetMapViewDistance(9e6);
                c.Warp.SetRate(100);
            });
            At(12.0, c => { Capture(c, "04_warp_100x"); LogSpans(c, "warp"); });
            At(20.0, c => { Capture(c, "05_warp_later"); LogSpans(c, "warp later"); });
            At(28.0, c => { Capture(c, "06_warp_later"); LogSpans(c, "warp later 2"); });
            At(28.1, c => { c.Warp.SetRate(1); c.View.SetMapViewDistance(3.5e6); });
            At(30.0, c => { Capture(c, "07_close_rails"); LogSpans(c, "close"); });
        }

        static void LogSpans(Context c, string tag)
        {
            var spans = c.Container.Resolve<IMapSystemsSpans>();
            double now = c.Universe.Time;
            var text = new System.Text.StringBuilder();
            foreach (SystemsSpan s in spans.Plan)
            {
                text.Append($" {(s.Kind == SystemsSpanKind.Shadow ? "shadow" : "LOS")} {s.Body} {(s.Start - now) / 60:F1}..{(s.End - now) / 60:F1} min " +
                            $"({s.Duration / 60:F2} min{(s.CutStart ? ", open" : "")}{(s.CutEnd ? ", cut" : "")});");
            }

            Debug.Log($"PlayCapture: map_systems {tag} source={spans.Source} plan spans:{text} unburnt {spans.Unburnt.Count}");
        }
    }
}

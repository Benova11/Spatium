using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// <c>plan_return</c> (S5 T5; UX return-and-entry §7.1–§7.3): the lander stack in a 100 km lunar orbit (<see cref="LunarOrbitStart"/>,
    /// its deorbit node and site removed), a TEI node placed by Core's trans-Earth planner (<see cref="ITransEarthPlanner"/>), the node panel
    /// with the return rows and the corridor gauge, then the map at Earth with the EI and splash markers, the footprint and the ground
    /// track, and the same one orbit later (the splash ~30° west). The rows' numbers are logged beside Core's.
    /// </summary>
    static partial class PlayCapture
    {
        static int s_teiNode;

        static void PlanReturn(List<Step> steps)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });

            At(0.1, c => FlyRequest(c, LunarOrbitStart.Request(c.Container)));
            At(0.6, c =>
            {
                IPlanningCommands commands = Commands(c);
                commands.DeleteNode(LunarOrbitStart.DeorbitNode);
                commands.ClearTarget();
                c.View.SetMapOpen(true);
                c.Container.Resolve<IMapFocus>().FocusVehicle();
                c.View.SetMapViewDistance(9e6);
            });
            At(1.0, c => c.Container.Resolve<IMapInteraction>().SelectBody(EarthBody));
            At(1.5, c =>
            {
                // The object card's way-home row (UX §7.5), then its proposal: the shortest return within the TEI budget.
                Capture(c, "00_object_card_return");
                bool planned = c.Container.Resolve<IReturnPlanningCommands>().PlanReturn();
                c.Container.Resolve<IMapInteraction>().ClearBodySelection();
                // The read model refreshes next frame: read the node Core's plan holds now (the S5 log printed `dv NaN` from the stale model).
                c.Universe.TryGetActiveVehicle(out IVehicleReader planner);
                FlightPlan plan = c.Container.Resolve<IFlightPlanReader>().PlanOf(planner.Id);
                s_teiNode = plan.Nodes.Count > 0 ? plan.Nodes[plan.Nodes.Count - 1].Id : 0;
                Debug.Log($"PlayCapture: plan_return TEI planned={planned} node {s_teiNode} dv {(plan.Nodes.Count > 0 ? plan.Nodes[0].DeltaVMagnitude : double.NaN):F1} m/s");
            });
            At(2.4, c => { Capture(c, "01_tei_node_panel"); LogReturn(c, "node panel"); });
            At(2.5, c =>
            {
                c.Container.Resolve<IMapFocus>().FocusBody(EarthBody);
                c.View.SetMapViewDistance(2.6e7);
            });
            At(3.5, c => { Capture(c, "02_earth_markers"); LogReturn(c, "earth"); });
            At(3.6, c =>
            {
                // One orbit later (UX §7.3 teaching): the planner's next TEI opportunity, the splash further west as the Earth turns.
                IPlanningCommands commands = Commands(c);
                double previous = c.Container.Resolve<IReturnPlanModel>().NodeTime;
                // The node the proposal put (the read model has it by now).
                IPlanningReadModel plan = Planning(c);
                s_teiNode = plan.Nodes.Count > 0 ? plan.Nodes[0].Id : s_teiNode;
                Debug.Log($"PlayCapture: plan_return first TEI node {s_teiNode} dv {(plan.Nodes.Count > 0 ? plan.Nodes[0].DeltaV : double.NaN):F1} m/s");
                commands.DeleteNode(s_teiNode);
                c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle);
                ReturnProposal p = c.Container.Resolve<ITransEarthPlanner>().Propose(vehicle.ReferenceBody, vehicle.State, c.Universe.Time, previous + 600.0,
                    2.7 * 86400.0);
                Debug.Log($"PlayCapture: plan_return next TEI proposal {p}");
                s_teiNode = commands.AddNode(p.NodeTime).NodeId;
                commands.SetComponents(s_teiNode, p.Prograde, p.Normal, p.Radial);
                commands.SelectNode(s_teiNode);
            });
            At(5.0, c => { Capture(c, "03_one_orbit_later"); LogReturn(c, "+1 orbit"); });
        }

        static void LogReturn(Context c, string tag)
        {
            var model = c.Container.Resolve<IReturnPlanModel>();
            EntryPrediction e = model.NodeEntry;
            EntryPrediction plan = model.PlanEntry;
            string Num(double v, string f = "F2") => v.ToString(f, Inv);
            Debug.Log($"PlayCapture: plan_return {tag} | node entry={e.HasEntry} fit={e.Fit} gamma={Num(e.FlightPathAngle * MathD.RadiansToDegrees)} deg " +
                      $"pe={Num(e.PeriapsisAltitude / 1000, "F1")} km EI in {Num((e.InterfaceTime - c.Universe.Time) / 3600, "F2")} h " +
                      $"landing {Num(e.LandingPoint.Latitude * MathD.RadiansToDegrees)},{Num(e.LandingPoint.Longitude * MathD.RadiansToDegrees)} {e.LandingKind} " +
                      $"return {Num((e.LandingTime - model.NodeTime) / 3600, "F2")} h | plan entry={plan.HasEntry} {Num(plan.FlightPathAngle * MathD.RadiansToDegrees)} deg");
        }
    }
}

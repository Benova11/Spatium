using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The planning captures (Sprint 4 T5): <c>plan_tli</c> — the LV-9 upper stack in a 200 km parking orbit, the Moon as
    /// target, a node driven to the brief's free return through <see cref="IPlanningCommands"/>, captured on the map at Earth and
    /// Moon focus, the gizmo with the node panel, the object card and the flight view's burn line and manoeuvre marker, then the
    /// node flown by hand for a few seconds (warp to its ignition, MNV hold, full throttle) with planned against remaining Δv logged;
    /// <c>plan_soi</c> — the same TLI flown impulsively, then <c>;</c> (warp to next event) to the SOI change, captured before,
    /// at and after it. Read-outs are logged as <c>PlayCapture:</c> lines for comparison with the brief.
    /// </summary>
    static partial class PlayCapture
    {
        const double FreeReturnDeltaV = ParkingOrbitStart.FreeReturnDeltaV;
        const double Periselene = 110e3;
        const double ReturnPerigee = 50e3;

        static int s_node;
        static bool s_arrived, s_after;
        static double s_arrivedAt;
        static int s_burnPhase;
        static double s_burnStartedAt;

        static IPlanningCommands Commands(Context c) => c.Container.Resolve<IPlanningCommands>();

        static IPlanningReadModel Planning(Context c) => c.Container.Resolve<IPlanningReadModel>();

        /// <summary>The shared start: the upper stack in orbit, the Moon targeted, a node solved to the free return.</summary>
        static void FreeReturnStart(List<Step> steps)
        {
            steps.Add(new Step { At = 0.1, Do = c => FlyRequest(c, ParkingOrbitStart.Request(c.Container)) });
            steps.Add(new Step { At = 0.5, Do = c =>
            {
                IPlanningCommands commands = Commands(c);
                // No hold to turn to: the stack coasts on rails (warp) until a scenario chooses a hold.
                c.Flight.SetHoldMode(AttitudeMode.Free);
                Debug.Log($"PlayCapture: target Moon set={commands.SetTarget(ParkingOrbitStart.Moon)}");
                // The start command placed the stack in orbit at session start (ParkingOrbitStartCommand).
                PlanEditResult added = commands.AddNode(ParkingOrbitStart.PlacedAt + ParkingOrbitStart.NodeAfter);
                s_node = added.NodeId;
                commands.SetComponents(s_node, FreeReturnDeltaV, 0, 0);
                Debug.Log($"PlayCapture: node {s_node} added ({added.Outcome}) at +{added.Time - c.Universe.Time:F0} s with {FreeReturnDeltaV} m/s prograde");
            } });
            steps.Add(new Step { At = 0.7, Do = c =>
            {
                ParkingOrbitStart.SolveFreeReturn(c.Container, s_node, FreeReturnDeltaV, Periselene, ReturnPerigee);
                Commands(c).SelectNode(s_node);
            } });
            steps.Add(new Step { At = 0.9, Do = LogPlan });
        }

        static void PlanTli(List<Step> steps)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });
            void Shot(double t, string shot) => At(t, c => Capture(c, shot));

            FreeReturnStart(steps);
            At(1.0, c =>
            {
                c.View.SetMapOpen(true);
                c.Container.Resolve<IMapFocus>().FocusBody(ParkingOrbitStart.Earth);
                c.View.SetMapViewDistance(1.25e9);
            });
            Shot(1.8, "01_map_earth_focus");
            At(1.9, c =>
            {
                c.Container.Resolve<IMapFocus>().FocusBody(ParkingOrbitStart.Moon);
                c.View.SetMapViewDistance(2.4e8);
            });
            Shot(2.6, "02_map_moon_focus");
            At(2.7, c =>
            {
                Commands(c).SelectNode(s_node);
                c.Container.Resolve<IMapFocus>().FocusNode(s_node);
                c.View.SetMapViewDistance(2.6e7);
            });
            Shot(3.4, "03_gizmo_node_panel");
            At(3.5, c =>
            {
                Commands(c).SelectNode(0);
                c.Container.Resolve<IMapInteraction>().SelectBody(ParkingOrbitStart.Moon);
                c.Container.Resolve<IMapFocus>().FocusBody(ParkingOrbitStart.Earth);
                c.View.SetMapViewDistance(9.0e8);
            });
            Shot(4.2, "04_object_card_target_block");
            At(4.3, c =>
            {
                c.View.SetMapOpen(false);
                c.Flight.SetHoldMode(AttitudeMode.Manoeuvre);
                c.Camera.SetOrbit(150f, 12f, 120f);
            });
            Shot(5.2, "05_flight_burn_line_navball");
            Shot(9.0, "06_flight_quiet_turning");
            At(9.1, LogPlan);
            At(9.2, c =>
            {
                Commands(c).SelectNode(s_node);
                c.Container.Resolve<IMapInteraction>().ClearBodySelection();
                c.View.SetMapOpen(true);
                c.Container.Resolve<IMapFocus>().FocusNode(s_node);
                c.View.SetMapViewDistance(7.0e6);
            });
            Shot(10.0, "07_map_leo_gizmo");

            // Flown by hand (review finding 5): ; to the ignition, MNV hold, full throttle for 4 s, cut. Remaining Δv must fall
            // from the planned value by what the accelerometers sense from the moment the engine lit.
            At(10.2, c =>
            {
                c.View.SetMapOpen(false);
                c.Flight.SetHoldMode(AttitudeMode.Manoeuvre);
                c.Camera.SetOrbit(150f, 12f, 120f);
                s_burnPhase = 0;
                Debug.Log($"PlayCapture: hand burn - warp to ignition={Commands(c).WarpToNextEvent()}");
            });
            for (int i = 0; i < 900; i++)
            {
                At(10.3 + i * 0.1, BurnByHand);
            }
        }

        /// <summary>
        /// Waits for warp to the node's ignition to finish, lights the engine at full throttle for 4 s and cuts it, logging the
        /// burn read-out (planned and remaining Δv, sensed, the node's state) every half second and the navball marker's source.
        /// </summary>
        static void BurnByHand(Context c)
        {
            IPlanningReadModel planning = Planning(c);
            BurnReadout burn = planning.Burn;
            if (s_burnPhase == 0)
            {
                // At the ignition, and pointed along the node's vector by the MNV hold (or given up on after 60 s).
                if (c.Container.Resolve<IWarpToEvent>().IsActive)
                {
                    s_burnStartedAt = Time.timeAsDouble;
                    return;
                }

                if (burn.AttitudeError > 3.0 * Math.PI / 180 && Time.timeAsDouble - s_burnStartedAt < 1.0)
                {
                    // On rails the hold cannot turn the stack: a dev turn puts its nose (+Z) on the node's vector.
                    var universe = c.Container.Resolve<UniverseState>();
                    if (universe.TryGetVehicle(universe.ActiveVehicleId, out VehicleState state) &&
                        c.Container.Resolve<IManoeuvreDirection>().TryGetDirection(state.Id, out Spatium.Core.Math.Vector3d along))
                    {
                        state.Attitude = Spatium.Core.Math.QuaternionD.FromTo(Spatium.Core.Math.Vector3d.UnitZ, along);
                        state.PreviousAttitude = state.Attitude;
                    }

                    return;
                }

                s_burnPhase = 1;
                s_burnStartedAt = Time.timeAsDouble;
                c.Flight.SetThrottle(1);
                if (c.Universe.TryGetActiveVehicle(out IVehicleReader stack) && stack.CurrentStage == 0)
                {
                    // The stack's engine is not lit until its first stage fires (Space).
                    c.Flight.RequestStage();
                }

                LogBurn(c, burn, "lit");
                return;
            }

            double elapsed = Time.timeAsDouble - s_burnStartedAt;
            if (s_burnPhase == 1 && elapsed >= 4.0)
            {
                s_burnPhase = 2;
                c.Flight.SetThrottle(0);
                LogBurn(c, burn, "cut");
                Capture(c, "08_flight_hand_burn");
                return;
            }

            if (s_burnPhase == 1 && System.Math.Abs(elapsed - System.Math.Round(elapsed * 2.0) / 2.0) < 0.05)
            {
                LogBurn(c, burn, "burning");
            }
            else if (s_burnPhase == 2 && elapsed >= 5.0)
            {
                s_burnPhase = 3;
                LogBurn(c, burn, "after");
            }
        }

        static void LogBurn(Context c, BurnReadout burn, string label)
        {
            var inv = CultureInfo.InvariantCulture;
            c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle);
            IPlanningReadModel planning = Planning(c);
            string state = planning.Nodes.Count > 0 ? planning.Nodes[0].State.ToString() : "-";
            bool marker = c.Container.Resolve<IManoeuvreDirection>().TryGetDirection(vehicle.Id, out Spatium.Core.Math.Vector3d direction);
            Debug.Log($"PlayCapture: hand burn {label} t={c.Universe.Time.ToString("F1", inv)} node={burn.NodeNumber} state={state} " +
                      $"planned={burn.DeltaVPlanned.ToString("F1", inv)} remaining={burn.DeltaVRemaining.ToString("F1", inv)} sensed={burn.IsSensed} " +
                      $"|sensedDv|={vehicle.SensedDeltaV.Magnitude.ToString("F1", inv)} thr={vehicle.Throttle.ToString("F2", inv)} " +
                      $"ignIn={burn.TimeToIgnition.ToString("F1", inv)} marker={marker} err={(burn.AttitudeError * 180 / Math.PI).ToString("F1", inv)}deg");
        }

        static void PlanSoi(List<Step> steps)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });
            void Shot(double t, string shot) => At(t, c => Capture(c, shot));

            FreeReturnStart(steps);
            At(1.0, c =>
            {
                ParkingOrbitStart.FlyNodeImpulsively(c.Container, s_node);
                c.View.SetMapOpen(true);
                c.Container.Resolve<IMapFocus>().FocusVehicle();
                c.View.SetMapViewDistance(1.25e9);
            });
            Shot(1.8, "01_before_coast");
            At(1.9, c => c.Container.Resolve<IMapFocus>().FocusBody(ParkingOrbitStart.Earth));
            At(2.0, c =>
            {
                IPlanningReadModel planning = Planning(c);
                bool warping = Commands(c).WarpToNextEvent();
                Debug.Log($"PlayCapture: ; pressed: warping={warping} next={planning.NextEvent.Kind} body={planning.NextEvent.Body} " +
                          $"in {(planning.NextEvent.EventTime - c.Universe.Time) / 3600:F2} h arrival in {(planning.NextEvent.ArrivalTime - c.Universe.Time) / 3600:F2} h");
            });
            Shot(2.4, "02_warping");
            for (int i = 0; i < 1200; i++)
            {
                At(2.5 + i * 0.05, WatchSoi);
            }
        }

        /// <summary>Captures the arrival (warp to event finished) and, two seconds later at ×1, the coast inside the Moon's sphere.</summary>
        static void WatchSoi(Context c)
        {
            var warp = c.Container.Resolve<IWarpToEvent>();
            c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle);
            var clock = c.Container.Resolve<ISimulationClock>();
            if (!s_arrived && !warp.IsActive)
            {
                s_arrived = true;
                s_arrivedAt = Time.timeAsDouble;
                Debug.Log($"PlayCapture: warp to event done at t={c.Universe.Time:F1} body={vehicle.ReferenceBody} warp={clock.WarpRate:F0} " +
                          $"SOI event was at {warp.Target.EventTime:F1} (overshoot {c.Universe.Time - warp.Target.EventTime:F2} s)");
                c.Container.Resolve<IMapFocus>().FocusVehicle();
                c.View.SetMapViewDistance(2.4e8);
                Capture(c, "03_at_soi_change");
            }
            else if (s_arrived && !s_after && Time.timeAsDouble - s_arrivedAt > 2.0)
            {
                s_after = true;
                Capture(c, "04_after_soi_map");
                c.View.SetMapOpen(false);
                c.Camera.SetOrbit(150f, 12f, 120f);
            }
            else if (s_after && Time.timeAsDouble - s_arrivedAt > 3.0 && Time.timeAsDouble - s_arrivedAt < 3.06)
            {
                Capture(c, "05_after_soi_hud");
                LogPlan(c);
            }
        }

        /// <summary>The planning read-outs, logged for comparison with the brief (§B reference values, §C free return).</summary>
        static void LogPlan(Context c)
        {
            IPlanningReadModel planning = Planning(c);
            var inv = CultureInfo.InvariantCulture;
            var text = new System.Text.StringBuilder("PlayCapture: plan ");
            text.Append("t=").Append(c.Universe.Time.ToString("F1", inv)).Append(" body=").Append(planning.ReferenceBody)
                .Append(" target=").Append(planning.TargetName).Append(" nodes=").Append(planning.Nodes.Count)
                .Append(" dvAvailable=").Append(planning.DeltaVAvailable.ToString("F0", inv)).Append(" shortfall=").Append(planning.Shortfall.ToString("F0", inv));
            if (planning.HasTargetReadout)
            {
                TargetReadout target = planning.TargetReadout;
                text.Append(" | target dist=").Append((target.Distance / 1000).ToString("F0", inv)).Append("km relInc=")
                    .Append((target.RelativeInclination * 180 / Math.PI).ToString("F2", inv)).Append("deg phaseNow=")
                    .Append((target.PhaseAngle * 180 / Math.PI).ToString("F2", inv)).Append("deg");
            }

            for (int i = 0; i < planning.Nodes.Count; i++)
            {
                PlanningNodeReadout node = planning.Nodes[i];
                BurnEstimate burn = node.Burn;
                text.Append(" | node ").Append(i + 1).Append(" state=").Append(node.State).Append(" in=").Append((node.Time - planning.Now).ToString("F0", inv))
                    .Append("s dv=").Append(node.DeltaV.ToString("F1", inv)).Append(" (P ").Append(node.Prograde.ToString("F1", inv)).Append(" N ")
                    .Append(node.Normal.ToString("F1", inv)).Append(" R ").Append(node.Radial.ToString("F1", inv)).Append(") burn=")
                    .Append(burn.BurnTime.ToString("F1", inv)).Append("s lead=").Append(burn.IgnitionLead.ToString("F1", inv)).Append("s loss=")
                    .Append(burn.FiniteBurnLoss.ToString("F1", inv)).Append(" periodShare=").Append(burn.PeriodFraction.ToString("F3", inv))
                    .Append(" ignitionsLeft=").Append(burn.IgnitionsLeft).Append(" stages=");
                for (int s = 0; s < burn.SegmentCount; s++)
                {
                    BurnStageSegment segment = node.Segments[s];
                    text.Append("S").Append(segment.Activation + 1).Append(':').Append(segment.DeltaV.ToString("F0", inv)).Append("m/s/")
                        .Append(segment.BurnTime.ToString("F0", inv)).Append("s ");
                }

                if (node.HasAnchor)
                {
                    TargetReadout atNode = c.Container.Resolve<ITargetReadoutCalculator>().Compute(node.Anchor.Body, node.Anchor.State, node.Time, planning.Target);
                    text.Append(" phaseAtNode=").Append((atNode.PhaseAngle * 180 / Math.PI).ToString("F2", inv)).Append("deg");
                }

                AppendEncounter(text, " result", node.Result.Encounter, planning.Now, inv);
            }

            AppendEncounter(text, " | PLAN", planning.PlanEncounter, planning.Now, inv);
            AppendEncounter(text, " | PATH", planning.PathEncounter, planning.Now, inv);
            if (planning.HasNextEvent)
            {
                text.Append(" | next=").Append(planning.NextEvent.Kind).Append(' ').Append(planning.NextEvent.Body).Append(" in ")
                    .Append(((planning.NextEvent.EventTime - planning.Now) / 3600).ToString("F2", inv)).Append("h");
            }

            Debug.Log(text.ToString());
        }

        static void AppendEncounter(System.Text.StringBuilder text, string label, EncounterReadout e, double now, IFormatProvider inv)
        {
            text.Append(label).Append(" encounter=").Append(e.Kind).Append(' ').Append(e.Body);
            if (e.Kind == EncounterKind.None)
            {
                return;
            }

            text.Append(" soiIn=").Append(((e.SoiEntryTime - now) / 3600).ToString("F2", inv)).Append("h caDist=")
                .Append((e.ClosestDistance / 1000).ToString("F1", inv)).Append("km peAlt=").Append((e.PeriapsisAltitude / 1000).ToString("F1", inv))
                .Append("km peIn=").Append(((e.PeriapsisTime - now) / 3600).ToString("F2", inv)).Append("h inc=")
                .Append((e.Inclination * 180 / Math.PI).ToString("F1", inv)).Append(e.IsRetrograde ? "deg(retro)" : "deg").Append(" vInf=")
                .Append(e.VInfinity.ToString("F1", inv)).Append(" exitIn=").Append(((e.SoiExitTime - now) / 3600).ToString("F2", inv))
                .Append("h returnPe=").Append((e.ReturnPeriapsisAltitude / 1000).ToString("F1", inv)).Append("km freeReturn=").Append(e.IsFreeReturn);
        }
    }
}

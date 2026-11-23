using System;
using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Planning;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// <c>mission_round_trip</c> (S5 T8): <c>mission_moon</c> to the Moon's surface, then the way home through the paths a pilot uses — the
    /// stay, ASCENT engaged from the surface (the return stage lights, the descent stage is left standing), its circularisation node by EXEC,
    /// the TEI proposal from the map's planner (an orbit later while the splash is on land), EXEC, the return corrections the map proposes
    /// at the LongRun's times (skipped under its smallest correction), ENTRY engaged before the interface, SPACE at the staging prompt to
    /// jettison the return stage, ENTRY GUIDED and the automatic chutes to the splashdown, its report and the mission summary. One
    /// <c>PlayCapture: mission_round_trip leg …</c> line per leg (Core's mission record against the budget line) to set beside the LongRun's.
    /// </summary>
    static partial class PlayCapture
    {
        enum ReturnStage
        {
            Stay, LiftOff, PlanCircularise, WarpCircularise, Circularise, PlanTei, PickTei, WarpTei, Tei, Mcc1, Mcc2, Mcc3, WarpEntry, Prep, Entry, Down,
            Hold, Done,
        }

        /// <summary>The LongRun's pilot on the way home (LunarMission.Return): the stay, the correction times, the smallest correction flown.</summary>
        const double SurfaceStay = 2 * 3600.0, SmallestCorrection = 0.05, CorrectionLead = 3600.0;

        /// <summary>
        /// ENTRY is engaged this long before the interface and the return stage jettisoned this long before it (the LongRun: 20 / 15 min; here
        /// 8 / 6 min — the entry's 4× physics warp is the run's wall time, and PREP needs a few minutes of turning).
        /// </summary>
        const double EntryEngageLead = 1200.0;

        const string LanderPart = "lander_descent_3m7";

        static ReturnStage s_return;
        static double s_landedAt, s_rtLegStart, s_releaseAt = double.NaN, s_separation3s = double.NaN, s_teiEnd, s_interface = double.NaN, s_downAt = double.NaN;
        static double s_gammaInterface = double.NaN, s_peakFluxSeen, s_correctionAt, s_wallReturn;
        static int s_rtShots, s_correctionsFlown, s_teiOrbits;
        static bool s_stowedForAscent;
        static double s_correctionsTotal, s_returnLoaded;
        static ProgramPhase s_rtPhase;

        /// <summary>Fixed steps after touchdown before the way home's driver acts (12 s at 0.02 s: past the hand-over from mission_moon's).</summary>
        const long ReturnAfterSteps = 600;

        static void MissionRoundTrip(List<Step> steps)
        {
            MissionMoon(steps);
            steps.Add(new Step { At = 0.65, Do = c =>
            {
                s_return = ReturnStage.Stay;
                s_stowedForAscent = false;
                s_rtShots = 0;
                s_correctionsFlown = 0;
                s_correctionsTotal = 0;
                s_teiOrbits = 0;
                s_earthShot = false;
                s_releaseAt = s_separation3s = s_interface = s_downAt = s_gammaInterface = double.NaN;
                s_peakFluxSeen = 0;
                s_wallReturn = Time.realtimeSinceStartupAsDouble;
                c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle);
                // S6 T11, determinism: the stay counts from the frame DESCENT's end was seen (a step), not from this scenario step.
                s_landedAt = s_touchdownAt;
                s_returnLoaded = Propellant(vehicle, "service_3m7");
                RoundTrip(c, $"surface stay from {MissionMet(s_landedAt)}; return stage {s_returnLoaded / 1000:F2} t; checkpoints {CheckpointsText(c)}");
                s_holdAt = 0.65;
                s_hold = ReturnFrame;
            } });
            steps.Add(new Step { At = 0.75, Do = c => RoundTrip(c, $"wall {(Time.realtimeSinceStartupAsDouble - s_wallStart) / 60:F1} min (return {(Time.realtimeSinceStartupAsDouble - s_wallReturn) / 60:F1} min)") });
        }

        /// <summary>The way home's per-frame driver (the scenario's hold after <c>mission_moon</c>'s): false once the summary is captured.</summary>
        static bool ReturnFrame(Context c)
        {
            if (Time.frameCount == s_missionFrame)
            {
                return true;
            }

            s_missionFrame = Time.frameCount;
            RunDeferred(c);
            if (!c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                return s_return != ReturnStage.Done;
            }

            SystemsSample(c);
            switch (s_return)
            {
                case ReturnStage.Stay: ReturnStay(c, vehicle); break;
                case ReturnStage.LiftOff: ReturnLiftOff(c, vehicle); break;
                case ReturnStage.PlanCircularise: ReturnPlanNode(c, vehicle, ReturnStage.WarpCircularise); break;
                case ReturnStage.WarpCircularise:
                case ReturnStage.WarpTei:
                    if (WarpToward(c, c.Container.Resolve<INodeBurnTiming>().IgnitionTime(vehicle.Id, 0) - MissionOrientLead))
                    {
                        // Brief §8: the return stage's burns peak over the wings' 0.5 g — stowed for each, out again after.
                        StowAll(c);
                        MissionEngageExec(c, vehicle);
                        s_rtLegStart = c.Universe.Time;
                        s_return = s_return + 1;
                    }

                    break;
                case ReturnStage.Circularise:
                    if (ReturnExec(c, vehicle, "circularise", "lunar_ascent"))
                    {
                        SystemsLeg(c, "circularise");
                        DeployForCoast(c);
                        s_return = ReturnStage.PlanTei;
                    }

                    break;
                case ReturnStage.PlanTei: ReturnPlanTei(c); break;
                case ReturnStage.PickTei: ReturnPickTei(c, vehicle); break;
                case ReturnStage.Tei:
                    if (ReturnExec(c, vehicle, "TEI", "tei"))
                    {
                        SystemsLeg(c, "TEI");
                        DeployForCoast(c);
                        TightenDeadBand(c);
                        s_teiEnd = c.Universe.Time;
                        s_correctionAt = s_teiEnd + 15 * 3600.0;
                        s_rtShots = 0;
                        s_return = ReturnStage.Mcc1;
                    }

                    break;
                case ReturnStage.Mcc1:
                case ReturnStage.Mcc2:
                case ReturnStage.Mcc3: ReturnCorrection(c, vehicle); break;
                case ReturnStage.WarpEntry:
                    if (s_jettisonLead > EntryEngageLead && !s_earlyJettisoned)
                    {
                        // systems_early_separation (§6.2): the return stage dropped hours before EI, by the pilot's two presses.
                        EarlyJettison(c);
                        break;
                    }

                    if (WarpToward(c, s_interface - EntryEngageLead))
                    {
                        ReturnEngageEntry(c, vehicle);
                    }

                    break;
                case ReturnStage.Prep: ReturnPrep(c, vehicle); break;
                case ReturnStage.Entry: ReturnEntry(c, vehicle); break;
                case ReturnStage.Down: ReturnDown(c, vehicle); break;
            }

            return s_return != ReturnStage.Done;
        }

        /// <summary>The stay (the LongRun's 2 h), then ASCENT from the surface: the program lights the return stage and releases the descent stage.</summary>
        static void ReturnStay(Context c, IVehicleReader vehicle)
        {
            // S6 T11, determinism: the way home starts a fixed number of steps after touchdown. This driver takes over from mission_moon's
            // at a scenario time, a varying number of frames after the landing; the frames between are ×1 on the ground with no input.
            if (c.Container.Resolve<Spatium.Core.Simulation.UniverseState>().StepCount < s_touchdownStep + ReturnAfterSteps)
            {
                c.Warp.SetRate(1);
                return;
            }

            // Brief §8: the wings and antenna stowed for the lunar ascent (the LongRun: 120 s before lift-off).
            if (!s_stowedForAscent)
            {
                if (WarpToward(c, s_landedAt + SurfaceStay - 120.0))
                {
                    SystemsLeg(c, "surface stay");
                    StowAll(c);
                    s_stowedForAscent = true;
                }

                return;
            }

            if (!WarpToward(c, s_landedAt + SurfaceStay))
            {
                return;
            }

            c.Camera.SetOrbit(140f, 12f, 70f);
            LogPrompt(c, "mission_round_trip before lift-off");
            Capture(c, "21_surface_before_liftoff");
            c.Autopilot.Engage(FlightProgramId.SurfaceAscent);
            s_rtLegStart = c.Universe.Time;
            s_rtPhase = ProgramPhase.None;
            RoundTrip(c, $"ASCENT engaged at {MissionMet(c.Universe.Time)}: {c.Autopilot.Status}");
            s_return = ReturnStage.LiftOff;
        }

        static void ReturnLiftOff(Context c, IVehicleReader vehicle)
        {
            ProgramStatus status = c.Autopilot.Status;
            if (status.Program == FlightProgramId.SurfaceAscent && status.Phase != s_rtPhase && status.Phase != ProgramPhase.None)
            {
                s_rtPhase = status.Phase;
                RoundTrip(c, $"ASCENT {status.Phase} at {MissionMet(c.Universe.Time)}, stage {vehicle.CurrentStage}, {vehicle.Mass / 1000:F2} t");
                if (status.Phase == ProgramPhase.SurfaceLiftOff)
                {
                    // The stage panel's HELD (the descent engine held shut) and the lift-off prompt, the tick after the HUD drew it.
                    Defer(d => { Capture(d, "22_lunar_liftoff"); LogPrompt(d, "mission_round_trip lift-off"); });
                }
                else if (status.Phase == ProgramPhase.SurfacePitch)
                {
                    c.Warp.SetRate(4);
                }
            }

            IVehicleReader descent = DescentStage(c, vehicle);
            if (descent != null && double.IsNaN(s_releaseAt))
            {
                s_releaseAt = c.Universe.Time;
                RoundTrip(c, $"release at {c.Universe.Time - s_rtLegStart:F2} s after engage: descent stage {descent.Situation}, {DescentEngines(descent)}");
            }

            if (descent != null && double.IsNaN(s_separation3s) && c.Universe.Time - s_releaseAt >= 3.0)
            {
                s_separation3s = (vehicle.Position - descent.Position).Magnitude;
                c.Camera.SetOrbit(150f, 28f, 140f);
                Defer(d => Capture(d, "23_descent_stage_left_climbing"));
            }

            if (descent != null && s_rtShots == 0 && c.Universe.Time - s_releaseAt >= 12.0)
            {
                s_rtShots = 1;
                c.Camera.SetOrbit(160f, 18f, 320f);
                Defer(d => Capture(d, "24_ascent_rise_over_descent_stage"));
            }

            if (vehicle.Program.Engaged || vehicle.Program.Outcome == ProgramOutcome.None || vehicle.Program.Report.Program != FlightProgramId.SurfaceAscent)
            {
                return;
            }

            c.Warp.SetRate(1);
            ProgramReport report = vehicle.Program.Report;
            descent = DescentStage(c, vehicle);
            RoundTrip(c, $"leg lunar ascent: {vehicle.Program.Outcome} at {MissionMet(c.Universe.Time)}, used {report.Value1:F1} m/s, circularisation proposed {report.Value2:F2} m/s " +
                         $"(node {report.NodeId}); orbit {Apsides(c, vehicle)}; descent stage {(descent == null ? "gone" : descent.Situation.ToString())}, separation {s_separation3s:F1} m " +
                         $"at T+3 s; {vehicle.Mass / 1000:F3} t; {StagePropellants(c, vehicle)}");
            c.Camera.SetOrbit(150f, 12f, 60f);
            Defer(d => { Capture(d, "25_ascent_cutoff"); LogHud(d, "mission_round_trip cut-off"); });
            SystemsLeg(c, "lunar ascent");
            DeployForCoast(c);
            s_return = ReturnStage.PlanCircularise;
        }

        /// <summary>The proposed node in the plan (the circularisation ASCENT left): flown next.</summary>
        static void ReturnPlanNode(Context c, IVehicleReader vehicle, ReturnStage next)
        {
            IPlanningReadModel planning = Planning(c);
            RoundTrip(c, $"plan: {planning.Nodes.Count} node(s), first {(planning.Nodes.Count > 0 ? planning.Nodes[0].DeltaV.ToString("F2", Inv) : "—")} m/s");
            s_return = planning.Nodes.Count > 0 ? next : ReturnStage.PlanTei;
        }

        /// <summary>
        /// EXEC under way on the way home: warp by phase (as <see cref="MissionExec"/>), the leg's numbers from Core's record at the end; true once
        /// this node's EXEC has ended (a report of another node is the last leg's).
        /// </summary>
        static bool ReturnExec(Context c, IVehicleReader vehicle, string leg, string recordLeg)
        {
            IFlightProgramReader program = vehicle.Program;
            ProgramPhase phase = c.Autopilot.Status.Phase;
            if (phase != s_missionPhase)
            {
                s_missionPhase = phase;
                if (phase == ProgramPhase.ExecBurn && leg == "TEI")
                {
                    c.Camera.SetOrbit(150f, 12f, 60f);
                    Defer(d => { Capture(d, "27_tei_burn"); LogHud(d, "mission_round_trip TEI burn"); });
                }
            }

            c.Warp.SetRate(phase == ProgramPhase.ExecWait ? 100000 : 4);
            if (program.Outcome == ProgramOutcome.None || program.Report.Program != FlightProgramId.Execute || program.Engaged || program.Report.NodeId != s_missionNode)
            {
                return false;
            }

            c.Warp.SetRate(1);
            ProgramReport report = program.Report;
            double used = (vehicle.SensedDeltaV - s_sensedAtBurn).Magnitude;
            RoundTrip(c, $"leg {leg}: {program.Outcome} at {MissionMet(c.Universe.Time)}, used {used:F1} m/s (record {recordLeg} {Record(c).UsedOn(recordLeg):F1}, budget {BudgetOf(c, recordLeg):F0}), " +
                         $"remaining {report.Value1 * 1000:F1} mm/s (vector {report.Value2 * 1000:F0} mm/s); orbit {Apsides(c, vehicle)}; {EntryLine(c)}; {StagePropellants(c, vehicle)}");
            DeleteFlownNode(c, vehicle);
            if (leg.StartsWith("MCC", StringComparison.Ordinal))
            {
                s_correctionsTotal += used;
            }

            return true;
        }

        /// <summary>TEI from the map: Earth selected, the object card's <c>Plan the return (TEI)</c> (its planner: the shortest return within the TEI budget).</summary>
        static void ReturnPlanTei(Context c)
        {
            Commands(c).ClearTarget();
            c.View.SetMapOpen(true);
            c.Container.Resolve<IMapFocus>().FocusVehicle();
            c.View.SetMapViewDistance(9e6);
            c.Container.Resolve<IMapInteraction>().SelectBody(EarthBody);
            Defer(d =>
            {
                bool planned = d.Container.Resolve<IReturnPlanningCommands>().PlanReturn();
                d.Container.Resolve<IMapInteraction>().ClearBodySelection();
                RoundTrip(d, $"TEI proposed={planned}: {AlertLine(d)}");
                s_return = ReturnStage.PickTei;
                s_rtShots = 0;
            });
        }

        /// <summary>The node panel's RESULT for the proposal: in the ocean, fly it; on land, one orbit later (UX §7.3's [+1 orbit]).</summary>
        static void ReturnPickTei(Context c, IVehicleReader vehicle)
        {
            // The return plan model re-predicts on the planning read model's interval: half a second of frames for the new node's RESULT.
            if (s_rtShots++ < 30)
            {
                return;
            }

            IReturnPlanModel model = c.Container.Resolve<IReturnPlanModel>();
            EntryPrediction entry = model.NodeEntry;
            IPlanningReadModel planning = Planning(c);
            string line = $"TEI node {(planning.Nodes.Count > 0 ? planning.Nodes[0].DeltaV.ToString("F1", Inv) : "—")} m/s at {MissionMet(model.NodeTime)}: γ_EI {entry.FlightPathAngle * 180 / Math.PI:F2} deg, " +
                          $"return {(entry.LandingTime - model.NodeTime) / 86400:F2} d, landing {entry.LandingPoint.Latitude * 180 / Math.PI:F2}, {entry.LandingPoint.Longitude * 180 / Math.PI:F2} {entry.LandingKind}";
            if (s_teiOrbits == 0)
            {
                Capture(c, "26_tei_node_panel");
            }

            if (entry.HasLandingPoint && entry.LandingKind != Spatium.Core.Terrain.SurfaceKind.Water && s_teiOrbits < 4 && planning.Nodes.Count > 0)
            {
                // +1 orbit: the same return time from the next pass (the planner's own proposal, as plan_return's).
                double returnTime = Math.Round((entry.InterfaceTime - model.NodeTime) / 8640.0) * 8640.0;
                Commands(c).DeleteNode(planning.Nodes[0].Id);
                ReturnProposal next = c.Container.Resolve<ITransEarthPlanner>().Propose(vehicle.ReferenceBody, vehicle.State, c.Universe.Time, model.NodeTime + 600.0, returnTime);
                if (!next.Found)
                {
                    throw new InvalidOperationException("PlayCapture: mission_round_trip found no TEI an orbit later: " + next);
                }

                int node = Commands(c).AddNode(next.NodeTime).NodeId;
                Commands(c).SetComponents(node, next.Prograde, next.Normal, next.Radial);
                Commands(c).SelectNode(node);
                s_teiOrbits++;
                RoundTrip(c, $"{line} - on land: one orbit later ({next})");
                s_rtShots = 0;
                return;
            }

            RoundTrip(c, $"{line}; {s_teiOrbits} orbit(s) waited");
            c.Container.Resolve<IMapFocus>().FocusBody(EarthBody);
            c.View.SetMapViewDistance(2.6e7);
            s_return = ReturnStage.Hold;
            Defer(d => Defer(e => Capture(e, "26b_tei_splash_marker")));
            // Gate B6: the same plan at another focus — the vehicle in lunar orbit, Earth off the screen: no EI or splash mark left behind.
            Defer(d => Defer(e => Defer(f =>
            {
                f.Container.Resolve<IMapFocus>().FocusVehicle();
                f.View.SetMapViewDistance(2.6e7);
                Defer(g => Defer(h => Defer(i => Capture(i, "26c_tei_marks_other_focus"))));
                Defer(g => Defer(h => Defer(i => Defer(j => { j.View.SetMapOpen(false); s_return = ReturnStage.WarpTei; }))));
            })));
        }

        /// <summary>A return correction at the LongRun's time (TEI + 15 h, EI − 15 h, EI − 3 h): the map's proposal an hour ahead, flown when ≥ 0.05 m/s.</summary>
        static void ReturnCorrection(Context c, IVehicleReader vehicle)
        {
            if (s_rtShots == 0)
            {
                if (!WarpToward(c, s_correctionAt - CorrectionLead))
                {
                    if (s_return == ReturnStage.Mcc1 && c.Universe.Time > s_teiEnd + 6 * 3600.0 && !s_earthShot)
                    {
                        s_earthShot = true;
                        c.View.SetMapOpen(true);
                        c.Container.Resolve<IMapFocus>().FocusVehicle();
                        c.View.SetMapViewDistance(4.5e8);
                        // Gate B6: three frames after the focus change so the overlay has laid out the new projection (the one-frame capture
                        // caught last frame's marker positions); Earth a few pixels across at this distance carries no marks.
                        Defer(d => Defer(e => Defer(f => { Capture(f, "28_earth_growing_coast"); f.View.SetMapOpen(false); })));
                    }

                    return;
                }

                // The plan is empty before a correction (a node left by an earlier one would be flown instead).
                ClearPlan(c);
                s_mccPlanned = c.Container.Resolve<IReturnPlanningCommands>().PlanCorrection();
                s_mccWait = 0;
                s_rtShots = 3;
                return;
            }

            if (s_rtShots == 3)
            {
                // The read model shows the new node on its next re-prediction: half a second of frames, then the proposal's size.
                if (s_mccWait++ < 30)
                {
                    return;
                }

                bool planned = s_mccPlanned;
                IPlanningReadModel planning = Planning(c);
                double dv = planning.Nodes.Count > 0 ? planning.Nodes[planning.Nodes.Count - 1].DeltaV : double.NaN;
                string name = "MCC-" + (1 + (int)(s_return - ReturnStage.Mcc1));
                RoundTrip(c, $"{name}: {planning.Nodes.Count} node(s) in the plan");
                if (!planned || !(dv >= SmallestCorrection))
                {
                    if (planning.Nodes.Count > 0 && planned)
                    {
                        Commands(c).DeleteNode(planning.Nodes[planning.Nodes.Count - 1].Id);
                    }

                    RoundTrip(c, $"leg {name}: not flown (proposal {(planned ? dv.ToString("F3", Inv) + " m/s" : "none")} under {SmallestCorrection} m/s); {EntryLine(c)}");
                    NextCorrection(c);
                    return;
                }

                RoundTrip(c, $"plan {name}: {dv:F3} m/s an hour on");
                s_rtShots = 1;
                return;
            }

            if (s_rtShots == 1)
            {
                if (WarpToward(c, c.Container.Resolve<INodeBurnTiming>().IgnitionTime(vehicle.Id, 0) - MissionOrientLead))
                {
                    StowAll(c);
                    MissionEngageExec(c, vehicle);
                    s_rtShots = 2;
                }

                return;
            }

            if (c.Autopilot.Status.State == ProgramState.Refused && !vehicle.Program.Engaged)
            {
                RoundTrip(c, $"MCC EXEC refused: {c.Autopilot.Status.Refusal.Kind}; not flown");
                ClearPlan(c);
                NextCorrection(c);
                return;
            }

            if (ReturnExec(c, vehicle, "MCC-" + (1 + (int)(s_return - ReturnStage.Mcc1)), "mcc_return"))
            {
                SystemsLeg(c, "MCC-" + (1 + (int)(s_return - ReturnStage.Mcc1)));
                DeployForCoast(c);
                s_correctionsFlown++;
                NextCorrection(c);
            }
        }

        static bool s_earthShot, s_mccPlanned;

        /// <summary>Deletes every node in the plan (as the pilot does with a flown or unwanted node).</summary>
        static void ClearPlan(Context c)
        {
            IPlanningReadModel planning = Planning(c);
            for (int i = planning.Nodes.Count - 1; i >= 0; i--)
            {
                Commands(c).DeleteNode(planning.Nodes[i].Id);
            }
        }
        static int s_mccWait;

        /// <summary>The next correction's time (EI − 15 h, EI − 3 h), then the warp to ENTRY's engage.</summary>
        static void NextCorrection(Context c)
        {
            s_rtShots = 0;
            double interface_ = c.Universe.Time + c.Container.Resolve<IEntryHudModel>().TimeToInterface;
            if (double.IsNaN(interface_))
            {
                throw new InvalidOperationException("PlayCapture: mission_round_trip has no entry on the path after " + s_return + ": " + EntryLine(c));
            }

            s_interface = interface_;
            if (s_return == ReturnStage.Mcc1)
            {
                s_correctionAt = interface_ - 15 * 3600.0;
            }
            else if (s_return == ReturnStage.Mcc2)
            {
                s_correctionAt = interface_ - 3 * 3600.0;
            }

            s_return = s_return == ReturnStage.Mcc3 ? ReturnStage.WarpEntry : s_return + 1;
            if (s_return == ReturnStage.WarpEntry)
            {
                RoundTrip(c, $"corrections {s_correctionsFlown} flown, {s_correctionsTotal:F2} m/s (record {Record(c).UsedOn("mcc_return"):F2}); EI at {MissionMet(s_interface)}; {EntryLine(c)}");
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Planning;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The flight computer's captures (Sprint 4 T4), driven through the game's own commands (<see cref="Spatium.Gameplay.Flight.IAutopilot"/>,
    /// <see cref="IPlanningCommands"/>, the warp and flight commands): <c>exec_tli</c> — the plan_tli start (LV-9 upper stack
    /// in its parking orbit, the free-return node solved), EXEC engaged, warp to the ignition, Space at STAGE, the burn at
    /// physics warp, the residual and the post-TLI periselene logged; then a mid-course correction planned to a 110 km
    /// periselene and flown by EXEC. <c>descent</c> — the lander stack in a 100 km lunar orbit (<see cref="LunarOrbitStart"/>):
    /// the deorbit flown by EXEC, then DESCENT from ARMED to LANDED with the phases, read-outs and touchdown report logged.
    /// Read-outs are <c>PlayCapture:</c> lines.
    /// </summary>
    static partial class PlayCapture
    {
        const double MidcourseAfter = 6 * 3600.0, MidcoursePeriselene = 110e3;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static int s_programStage;
        static ProgramPhase s_lastPhase;
        static int s_midcourseNode;
        static bool s_stagePressed;
        static int s_probes;

        static void ExecTli(List<Step> steps)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });

            FreeReturnStart(steps);
            At(1.0, c =>
            {
                c.Camera.SetOrbit(150f, 12f, 120f);
                IPlanningReadModel planning = Planning(c);
                if (planning.Nodes.Count > 0)
                {
                    BurnEstimate burn = planning.Nodes[0].Burn;
                    Debug.Log($"PlayCapture: exec_tli planned {planning.Nodes[0].DeltaV.ToString("F1", Inv)} m/s, burn {burn.BurnTime.ToString("F1", Inv)} s, " +
                              $"lead {burn.IgnitionLead.ToString("F1", Inv)} s, finite-burn loss {burn.FiniteBurnLoss.ToString("F2", Inv)} m/s");
                }

                Debug.Log($"PlayCapture: exec_tli G selects {c.Autopilot.Selection}");
                c.Container.Resolve<Spatium.UI.Hud.IProgramList>().ToggleList();
            });
            At(1.3, c =>
            {
                Capture(c, "00_prog_list");
                c.Container.Resolve<Spatium.UI.Hud.IProgramList>().ToggleList();
                c.Autopilot.Engage(FlightProgramId.Execute);
                s_programStage = 0;
                s_lastPhase = ProgramPhase.None;
            });
            At(1.6, c => Debug.Log($"PlayCapture: exec_tli engaged: {c.Autopilot.Status}; ; warp to ignition={Commands(c).WarpToNextEvent()}"));
            for (int i = 0; i < 4000; i++)
            {
                At(1.7 + i * 0.25, WatchExecTli);
            }
        }

        static void WatchExecTli(Context c)
        {
            RunDeferred(c);
            if (s_programStage >= 4 || !c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                return;
            }

            IFlightProgramReader program = vehicle.Program;
            TrackPhase(c, vehicle, "exec_tli");
            if (s_programStage == 0 || s_programStage == 2)
            {
                if (program.Outcome == ProgramOutcome.None)
                {
                    return;
                }

                string leg = s_programStage == 0 ? "TLI" : "MCC";
                ProgramReport report = program.Report;
                c.Warp.SetRate(1);
                string doneShot = s_programStage == 0 ? "02_tli_done" : "04_mcc_done";
                Defer(d => { Capture(d, doneShot); LogHud(d, "exec_tli " + doneShot); });
                Debug.Log($"PlayCapture: exec_tli {leg} {program.Outcome} at t={c.Universe.Time.ToString("F1", Inv)}: remaining {report.Value1.ToString("F3", Inv)} m/s, " +
                          $"residual {(report.Value2 * 1000).ToString("F1", Inv)} mm/s (P {report.Residual.X.ToString("F4", Inv)} N {report.Residual.Y.ToString("F4", Inv)} " +
                          $"R {report.Residual.Z.ToString("F4", Inv)}); {c.Container.Resolve<Spatium.Gameplay.Hud.IFlightHudModel>().Program}");
                s_programStage++;
                return;
            }

            if (s_programStage == 1 || s_programStage == 3)
            {
                // The path's periselene after the burn (the flown node left the plan).
                ParkingOrbitStart.Evaluate(c.Container, AddProbeNode(c), c.Universe.Time + 60.0, 0.0, out double periselene, out double perigee, out _);
                Commands(c).DeleteNode(s_midcourseNode);
                s_midcourseNode = 0;
                string leg = s_programStage == 1 ? "post-TLI" : "post-MCC";
                Debug.Log($"PlayCapture: exec_tli {leg} periselene {(periselene / 1000).ToString("F1", Inv)} km, return perigee {(perigee / 1000).ToString("F1", Inv)} km");
                if (s_programStage == 3)
                {
                    s_programStage = 4;
                    EndScenario();
                    return;
                }

                // Plan the mid-course correction 6 h on: prograde Δv by secant onto a 110 km periselene.
                PlanEditResult added = Commands(c).AddNode(c.Universe.Time + MidcourseAfter);
                s_midcourseNode = added.NodeId;
                double time = added.Time, x0 = 0.0, x1 = 0.5;
                ParkingOrbitStart.Evaluate(c.Container, s_midcourseNode, time, x0, out double f0, out _, out _);
                ParkingOrbitStart.Evaluate(c.Container, s_midcourseNode, time, x1, out double f1, out _, out _);
                f0 -= MidcoursePeriselene;
                f1 -= MidcoursePeriselene;
                for (int i = 0; i < 20 && Math.Abs(f1) > 200.0 && Math.Abs(f1 - f0) > 1e-9; i++)
                {
                    double x2 = x1 - f1 * (x1 - x0) / (f1 - f0);
                    x0 = x1;
                    f0 = f1;
                    x1 = Math.Max(-60.0, Math.Min(60.0, x2));
                    ParkingOrbitStart.Evaluate(c.Container, s_midcourseNode, time, x1, out f1, out _, out _);
                    f1 -= MidcoursePeriselene;
                }

                Commands(c).EndDrag();
                Debug.Log($"PlayCapture: exec_tli MCC planned {x1.ToString("F2", Inv)} m/s prograde at +{(time - c.Universe.Time) / 3600:F1} h -> periselene " +
                          $"{((f1 + MidcoursePeriselene) / 1000).ToString("F1", Inv)} km; G selects {c.Autopilot.Selection}");
                c.Autopilot.Engage(FlightProgramId.Execute);
                s_lastPhase = ProgramPhase.None;
                s_stagePressed = false;
                s_programStage = 2;
                s_midcourseNode = 0;
                return;
            }
        }

        /// <summary>A throwaway node a minute on (Evaluate reads the path through a node with no Δv); deleted by the caller.</summary>
        static int AddProbeNode(Context c)
        {
            s_midcourseNode = Commands(c).AddNode(c.Universe.Time + 60.0).NodeId;
            return s_midcourseNode;
        }

        /// <summary>
        /// Logs the running program's phase changes and acts on them as a pilot would: warp to the ignition once EXEC waits,
        /// Space at STAGE, physics warp ×4 through a long burn; a shot at the first burn.
        /// </summary>
        static void TrackPhase(Context c, IVehicleReader vehicle, string scenario)
        {
            ProgramStatus status = c.Autopilot.Status;
            ProgramPhase phase = status.Phase;
            if (phase == s_lastPhase)
            {
                return;
            }

            s_lastPhase = phase;
            c.Container.Resolve<ISurfaceReadouts>().TryGet(vehicle.Id, 0.0, out SurfaceReadout surface);
            Debug.Log($"PlayCapture: {scenario} t={c.Universe.Time.ToString("F1", Inv)} phase {phase}: {status} | warp {c.Container.Resolve<ISimulationClock>().WarpRate:F0} " +
                      $"limit {c.Container.Resolve<IWarpLimits>().Current().Reason} radar {surface.RadarAltitude.ToString("F0", Inv)} m " +
                      $"v_z {surface.VerticalSpeed.ToString("F1", Inv)} v_h {surface.HorizontalSpeed.ToString("F1", Inv)} m/s mass {(vehicle.Mass / 1000).ToString("F2", Inv)} t");
            string leg = scenario == "exec_tli" ? (s_programStage == 0 ? "tli" : "mcc") : "deorbit";
            switch (phase)
            {
                case ProgramPhase.ExecOrient:
                    if (scenario == "exec_tli" && s_programStage == 0)
                    {
                        Defer(d => { Capture(d, "01a_orient"); LogHud(d, scenario + " ORIENT"); });
                    }

                    break;
                case ProgramPhase.ExecWait:
                    // The countdown at 1×, then warp to the ignition.
                    Defer(d =>
                    {
                        if (scenario == "exec_tli" && s_programStage == 0)
                        {
                            Capture(d, "01b_wait_countdown");
                            LogHud(d, scenario + " WAIT");
                        }

                        if (!d.Container.Resolve<IWarpToEvent>().IsActive)
                        {
                            Debug.Log($"PlayCapture: {scenario} ; warp to ignition={Commands(d).WarpToNextEvent()}");
                        }
                    });
                    break;
                case ProgramPhase.ExecStage:
                    if (!s_stagePressed)
                    {
                        s_stagePressed = true;
                        c.Warp.SetRate(1);
                        // The STAGE prompt on screen first, then SPACE.
                        Defer(d =>
                        {
                            Capture(d, "01d_" + leg + "_stage_prompt");
                            LogHud(d, scenario + " STAGE");
                            LogPrompt(d, scenario + " STAGE (the staging pair)");
                            d.Flight.RequestStage();
                            Debug.Log($"PlayCapture: {scenario} Space pressed at STAGE");
                            // The pair: separation, then the next engine's ignition; the prompt counts the lock-out down.
                            Defer(e => Defer(f => { Capture(f, "01e_" + leg + "_lockout"); LogPrompt(f, scenario + " after the pair (lock-out)"); }));
                        });
                    }

                    break;
                case ProgramPhase.ExecBurn:
                    Defer(d =>
                    {
                        Capture(d, scenario == "exec_tli" ? (s_programStage == 0 ? "01c_tli_burn" : "03_mcc_burn") : "01_deorbit_burn");
                        LogHud(d, scenario + " BURN");
                        d.Warp.SetRate(4);
                    });
                    break;
                case ProgramPhase.DescentArmed:
                    Defer(d => { Capture(d, "02b_armed_pdi"); LogHud(d, "descent ARMED"); });
                    break;
                case ProgramPhase.DescentBraking:
                    c.Warp.SetRate(1);
                    Defer(d => { Capture(d, "03_braking"); LogHud(d, "descent BRAKING"); LogPrompt(d, "descent BRAKING (firing stage: press twice)"); d.Warp.SetRate(4); });
                    break;
                case ProgramPhase.DescentApproach:
                    c.Warp.SetRate(1);
                    Defer(d =>
                    {
                        Capture(d, "04_approach");
                        LogHud(d, "descent APPROACH");
                        RedesignationResult moved = d.Container.Resolve<Spatium.Gameplay.Flight.ISiteRedesignation>().Redesignate(100.0, 0.0);
                        Debug.Log($"PlayCapture: {scenario} redesignated 100 m downrange: {moved.Outcome} (asked {moved.Requested:F0} m, reach {moved.Reachable:F0} m)");
                        Defer(e => { Capture(e, "04b_redesignated"); LogHud(e, "descent APPROACH after redesignation"); });
                    });
                    break;
                case ProgramPhase.DescentTerminal:
                    Defer(d =>
                    {
                        Capture(d, "05_terminal");
                        LogHud(d, "descent TERMINAL");
                        var camera = d.Container.Resolve<Spatium.Gameplay.Cameras.ICameraModeReader>();
                        // DOWN directly: the lander stack carries the capsule, so V would offer COCKPIT first (return UX §11.1).
                        d.Container.Resolve<Spatium.Gameplay.Cameras.ICameraModeCommands>().Select(Spatium.Gameplay.Cameras.CameraMode.Down);
                        Debug.Log($"PlayCapture: {scenario} V -> {camera.Mode} (near ground {camera.NearGround})");
                        Defer(e =>
                        {
                            Capture(e, "05b_terminal_down");
                            e.Container.Resolve<Spatium.Gameplay.Cameras.ICameraModeCommands>().Select(Spatium.Gameplay.Cameras.CameraMode.Chase);
                            // A deliberate first SPACE in terminal descent: it only arms the drop of the firing descent stage, and lapses.
                            InjectStageRequest(e);
                            Debug.Log($"PlayCapture: {scenario} SPACE in TERMINAL (stage request injected)");
                            Defer(f =>
                            {
                                Capture(f, "05d_terminal_space_armed");
                                LogPrompt(f, scenario + " TERMINAL after one SPACE");
                                double expiry = f.Universe.Time + StagingSettings.Default.ConfirmWindow + 0.3;
                                DeferUntil(expiry, g =>
                                {
                                    Capture(g, "05e_terminal_space_expired");
                                    LogPrompt(g, scenario + " TERMINAL after the confirm window");
                                    Debug.Log($"PlayCapture: {scenario} vehicles {g.Universe.Vehicles.Count}, stage {(g.Universe.TryGetActiveVehicle(out IVehicleReader v) ? v.CurrentStage : -1)} (nothing dropped)");
                                });
                            });
                        });
                    });
                    break;
                case ProgramPhase.DescentContact:
                    Capture(c, "05c_contact");
                    LogHud(c, "descent CONTACT");
                    break;
            }
        }

        static void Descent(List<Step> steps)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });

            s_scenario = s_scenario ?? "descent";
            steps.Add(new Step { At = 0.1, Do = c => FlyRequest(c, LunarOrbitStart.Request(c.Container)) });
            At(0.6, c =>
            {
                c.Camera.SetOrbit(150f, 12f, 120f);
                c.Flight.SetThrottle(0);
                s_programStage = 0;
                s_lastPhase = ProgramPhase.None;
                s_stagePressed = false;
                Debug.Log($"PlayCapture: descent G selects {c.Autopilot.Selection}; DESCENT now: " +
                          $"{c.Container.Resolve<IFlightComputer>().Availability(c.Universe.ActiveVehicleId, FlightProgramId.Descent)}");
            });
            At(1.0, c =>
            {
                c.Autopilot.Engage(FlightProgramId.Execute);
                Capture(c, "00_lunar_orbit");
            });
            for (int i = 0; i < 24000; i++)
            {
                At(1.2 + i * 0.1, WatchDescent);
            }
        }

        static void WatchDescent(Context c)
        {
            RunDeferred(c);
            if (s_programStage >= 2 || !c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                return;
            }

            IFlightProgramReader program = vehicle.Program;
            if (HardLandingCut(c, vehicle))
            {
                return;
            }

            TrackPhase(c, vehicle, s_scenario);
            if (++s_probes % 200 == 0)
            {
                // Every 20 s of scenario time: where the descent is and what holds warp down.
                c.Container.Resolve<ISurfaceReadouts>().TryGet(vehicle.Id, 0.0, out SurfaceReadout surface);
                Debug.Log($"PlayCapture: descent probe t={c.Universe.Time.ToString("F1", Inv)} {c.Autopilot.Status} warp {c.Container.Resolve<ISimulationClock>().WarpRate:F0} " +
                          $"limit {c.Container.Resolve<IWarpLimits>().Current().Reason} radar {surface.RadarAltitude.ToString("F0", Inv)} m situation {vehicle.Situation}");
            }

            FlightProgramId leg = s_programStage == 0 ? FlightProgramId.Execute : FlightProgramId.Descent;
            if (program.Outcome == ProgramOutcome.None || program.Report.Program != leg)
            {
                // Still flying, or the last outcome is the previous program's (the engage not yet consumed).
                return;
            }

            ProgramReport report = program.Report;
            if (s_programStage == 0)
            {
                c.Warp.SetRate(1);
                Capture(c, "02_deorbit_done");
                LogHud(c, "descent deorbit done");
                Spatium.Core.Bodies.CelestialBodyDefinition moon = c.Container.Resolve<Spatium.Core.Bodies.IBodyCatalog>().Get(LunarOrbitStart.Moon);
                double periselene = Periapsis(vehicle, moon.GravitationalParameter) - moon.Radius;
                Debug.Log($"PlayCapture: descent deorbit {program.Outcome}: residual {(report.Value2 * 1000).ToString("F1", Inv)} mm/s, periselene " +
                          $"{(periselene / 1000).ToString("F2", Inv)} km; G selects {c.Autopilot.Selection}; DESCENT " +
                          $"{c.Container.Resolve<IFlightComputer>().Availability(vehicle.Id, FlightProgramId.Descent)}");
                c.Autopilot.Engage(FlightProgramId.Descent);
                s_lastPhase = ProgramPhase.None;
                s_programStage = 1;
                // Warp toward PDI: DESCENT's own warp schedule stops the rails jump where it starts flying its hold.
                c.Warp.SetRate(1000);
                return;
            }

            c.Warp.SetRate(1);
            bool touched = c.Container.Resolve<ITouchdownReader>().TryGetLastTouchdown(vehicle.Id, out TouchdownReport touchdown);
            Debug.Log($"PlayCapture: descent {program.Outcome} at t={c.Universe.Time.ToString("F1", Inv)}: {report.Value2.ToString("F1", Inv)} m from the site, " +
                      $"Δv from PDI {report.Value1.ToString("F1", Inv)} m/s; HUD: {c.Container.Resolve<Spatium.Gameplay.Hud.IFlightHudModel>().Program}");
            if (touched)
            {
                Debug.Log($"PlayCapture: descent touchdown {touchdown.Outcome}: sink {touchdown.SinkRate.ToString("F2", Inv)} m/s, horizontal " +
                          $"{touchdown.HorizontalSpeed.ToString("F2", Inv)} m/s, tilt {(touchdown.Tilt * 180 / Math.PI).ToString("F2", Inv)} deg, slope " +
                          $"{(touchdown.Slope * 180 / Math.PI).ToString("F2", Inv)} deg, settled tilt {(touchdown.SettledTilt * 180 / Math.PI).ToString("F2", Inv)} deg, " +
                          $"exceeded {touchdown.Exceeded}; mass {(vehicle.Mass / 1000).ToString("F2", Inv)} t");
            }

            var site = c.Container.Resolve<ILandingSiteReadouts>();
            Debug.Log($"PlayCapture: descent Sun {(site.SunElevation(LunarOrbitStart.Moon, LunarOrbitStart.SiteLatitude, LunarOrbitStart.SiteLongitude, c.Universe.Time) * 180 / Math.PI).ToString("F1", Inv)} deg over the site");
            // The touchdown report on the alert line and the LANDED line a moment later, then the end.
            s_programStage = 2;
            Defer(d => { Capture(d, s_scenario == "hard_landing" ? "02_hard_landing" : "06_landed"); LogHud(d, s_scenario + " landed"); LogPrompt(d, s_scenario + " landed (lift-off)"); });
            Defer(d =>
            {
                Capture(d, s_scenario == "hard_landing" ? "03_after" : "06b_landed_report");
                LogHud(d, s_scenario + " after");
                // UX gate S6 re-run C1: the landed power caution follows the touchdown advisory (its 5 s on the line); a few seconds past it.
                DeferUntil(d.Universe.Time + 8.0, e => { Capture(e, s_scenario == "hard_landing" ? "04_settled" : "06c_landed_caution"); LogHud(e, s_scenario + " settled"); EndScenario(); });
            });
        }

        /// <summary>Ends the scenario after the running step (its remaining probes are not needed).</summary>
        static void EndScenario() => s_next = s_steps.Count - 1;

        static double Periapsis(IVehicleReader vehicle, double mu)
        {
            double r = vehicle.State.Position.Magnitude;
            double a = 1.0 / (2.0 / r - vehicle.State.Velocity.SqrMagnitude / mu);
            double h = Spatium.Core.Math.Vector3d.Cross(vehicle.State.Position, vehicle.State.Velocity).Magnitude;
            return a * (1 - Math.Sqrt(Math.Max(0, 1 - h * h / (mu * a))));
        }
    }
}

using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Planning;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The way home's programs on screen (S5 T5, after T4): <c>lunar_liftoff</c> — the lander stack standing at the site, ASCENT from the
    /// surface (LIFT-OFF, RISE, PITCH, GUIDED, CUT-OFF) to 15 × 100 km, then its circularisation node flown by EXEC; <c>checkpoint_revert</c>
    /// — the lander stack in lunar orbit: a checkpoint, a stage dropped, the flight menu's checkpoint row, the restore, and the stage count
    /// and parts logged after it (no stage request nobody pressed). The PROGRAM block and HUD numbers are logged as <c>PlayCapture:</c> lines.
    /// </summary>
    static partial class PlayCapture
    {
        static ProgramPhase s_liftoffPhase;
        static int s_liftoffStage;

        static void LunarLiftoff(List<Step> steps)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });
            const double Lat = MoonStart.SiteLatitudeDegrees, Lon = MoonStart.SiteLongitudeDegrees;

            s_liftoffStage = 0;
            s_liftoffPhase = ProgramPhase.None;
            At(0.02, c => Get<Spatium.Gameplay.Bodies.ITerrainLoader>(c).Request(new BodyId("moon")));
            At(0.05, c =>
            {
                double started = Time.realtimeSinceStartupAsDouble;
                s_holdAt = 0.05;
                s_hold = ctx => !Get<Spatium.Core.Terrain.IHeightFieldSource>(ctx).TryGet(new BodyId("moon"), out _)
                                && Time.realtimeSinceStartupAsDouble - started < 60.0;
            });
            At(0.3, c => MoonStart.SetSunElevation(c.Container, Lat, Lon, 20.0));
            At(0.4, c => MoonStart.Landed(c.Container, Lat, Lon));
            At(0.5, c => c.Camera.SetOrbit(140f, 6f, 60f));
            s_liftoffStage = -1;
            for (int i = 0; i < 6000; i++)
            {
                At(1.0 + i * 0.25, WatchLiftoff);
            }
        }

        static void WatchLiftoff(Context c)
        {
            RunDeferred(c);
            if (s_liftoffStage >= 9 || !c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                return;
            }

            if (s_liftoffStage == -1)
            {
                // Settled on its legs first (Core's Landed), then ASCENT from the surface.
                if (vehicle.Situation != Situation.Landed)
                {
                    return;
                }

                s_liftoffStage = 0;
                Defer(d => { Capture(d, "01_landed_surface_block"); LogLiftoff(d, "landed"); });
                Defer(d =>
                {
                    d.Autopilot.Engage(FlightProgramId.SurfaceAscent);
                    Debug.Log($"PlayCapture: lunar_liftoff ASCENT requested; selection {d.Autopilot.Selection}");
                });
                return;
            }

            ProgramStatus status = c.Autopilot.Status;
            if (status.Program == FlightProgramId.SurfaceAscent && status.Phase != s_liftoffPhase && status.Phase != ProgramPhase.None)
            {
                s_liftoffPhase = status.Phase;
                string shot = "02_" + (int)status.Phase + "_" + status.Phase;
                Defer(d => { Capture(d, shot); LogLiftoff(d, status.Phase.ToString()); });
                if (status.Phase == ProgramPhase.SurfaceRise)
                {
                    c.Camera.SetOrbit(150f, 10f, 90f);
                }

                if (status.Phase == ProgramPhase.SurfacePitch)
                {
                    c.Warp.SetRate(4);
                }
            }

            if (s_liftoffStage == 0 && status.State == ProgramState.Refused)
            {
                Debug.Log($"PlayCapture: lunar_liftoff ASCENT refused: {status.Refusal.Kind} {status.Refusal.Value1:F2} {status.Refusal.Value2:F2}");
                Defer(d => Capture(d, "02_refused"));
                s_liftoffStage = 9;
                Defer(d => EndScenario());
                return;
            }

            if (s_liftoffStage == 0 && !vehicle.Program.Engaged && vehicle.Program.Outcome != ProgramOutcome.None && s_liftoffPhase != ProgramPhase.None)
            {
                c.Warp.SetRate(1);
                s_liftoffStage = 1;
                Defer(d => { Capture(d, "03_orbit_after_ascent"); LogLiftoff(d, "ascent " + vehicle.Program.Outcome); });
                return;
            }

            if (s_liftoffStage == 1)
            {
                IPlanningReadModel planning = Planning(c);
                Debug.Log($"PlayCapture: lunar_liftoff after ASCENT: {planning.Nodes.Count} node(s) in the plan");
                if (planning.Nodes.Count == 0)
                {
                    s_liftoffStage = 9;
                    EndScenario();
                    return;
                }

                c.Autopilot.Engage(FlightProgramId.Execute);
                Debug.Log($"PlayCapture: lunar_liftoff EXEC on the circularisation node; warp to it={Commands(c).WarpToNextEvent()}");
                s_liftoffStage = 2;
                return;
            }

            if (s_liftoffStage == 2 && !vehicle.Program.Engaged && vehicle.Program.Outcome != ProgramOutcome.None)
            {
                s_liftoffStage = 9;
                c.Warp.SetRate(1);
                Defer(d => { Capture(d, "04_circularised"); LogLiftoff(d, "circularised " + vehicle.Program.Outcome); });
                Defer(d => EndScenario());
            }
        }

        static void LogLiftoff(Context c, string tag)
        {
            var hud = c.Container.Resolve<IFlightHudModel>();
            var alerts = c.Container.Resolve<IAlertFeed>();
            var text = new Spatium.UI.Hud.ProgramText(c.Container.Resolve<Spatium.UI.Formatting.IUnitFormatter>());
            ProgramStatus status = hud.Program;
            text.Status(in status);
            Debug.Log($"PlayCapture: lunar_liftoff {tag} | program {Spatium.UI.Hud.ProgramText.Chip(in status, hud.ProgramSelection)} {status.State} " +
                      $"'{text.StatusText}' | alt {(hud.Altitude / 1000).ToString("F2", Inv)} km Ap {(hud.ApoapsisAltitude / 1000).ToString("F1", Inv)} km " +
                      $"Pe {(hud.PeriapsisAltitude / 1000).ToString("F1", Inv)} km Inc {(hud.Inclination * 180 / Math.PI).ToString("F2", Inv)} deg | " +
                      $"alert {(alerts.HasAlert ? alerts.Current.Kind.ToString() : "none")}");
            // Gate B5 / S10 proof: the stage rows as the HUD lists them (the left stage below with no Δv until the release) and the RETURN row.
            var rows = new System.Text.StringBuilder();
            foreach (HudStage row in hud.Stages)
            {
                rows.Append(row.Label).Append(' ').Append((row.PropellantFraction * 100).ToString("F0", Inv)).Append("% ")
                    .Append(row.DeltaV.ToString("F0", Inv)).Append(" m/s").Append(row.Current ? "* | " : " | ");
            }

            var window = c.Container.Resolve<ISurfaceWindowModel>();
            Debug.Log($"PlayCapture: lunar_liftoff {tag} stages {rows}staging {hud.Staging.Kind} release pending {hud.Staging.ReleasePending} | RETURN " +
                      (window.ReturnShown
                          ? $"TEI {window.ReturnTei.ToString("F0", Inv)} ascent {window.ReturnAscent.ToString("F0", Inv)} have {window.ReturnHave.ToString("F0", Inv)} short {window.ReturnShortfall.ToString("F0", Inv)}"
                          : "not shown") +
                      $" | next line {c.Container.Resolve<INextEventLine>().Line.Kind}");
        }

        static int s_revertStage, s_partsBefore, s_stageBefore, s_requestsBefore;

        static void CheckpointRevert(List<Step> steps)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });

            At(0.1, c => FlyRequest(c, LunarOrbitStart.Request(c.Container)));
            At(0.6, c =>
            {
                c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle);
                c.Container.Resolve<ISimulationCheckpoints>().Take(CheckpointKind.BeforeBurn, vehicle.ReferenceBody, -1);
                s_partsBefore = vehicle.Parts.Count;
                s_stageBefore = vehicle.CurrentStage;
                s_requestsBefore = vehicle.LastStageRequestCount;
                Debug.Log($"PlayCapture: checkpoint_revert checkpoint taken: parts {s_partsBefore}, stage {s_stageBefore}, stage requests {s_requestsBefore}");
                c.Camera.SetOrbit(150f, 10f, 60f);
            });
            At(1.0, c => Capture(c, "01_checkpoint_taken"));
            At(1.2, c => c.Flight.RequestStage());
            At(1.4, c => c.Flight.RequestStage());
            At(3.0, c =>
            {
                c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle);
                Capture(c, "02_after_staging");
                Debug.Log($"PlayCapture: checkpoint_revert after two stage presses: parts {vehicle.Parts.Count}, stage {vehicle.CurrentStage}, " +
                          $"stage requests {vehicle.LastStageRequestCount}");
                c.Container.Resolve<Spatium.UI.Hud.IFlightMenu>().Open();
            });
            At(3.5, c => Capture(c, "03_menu_checkpoint_row"));
            At(3.6, c =>
            {
                // The player's path (S5 T8): the flight menu's revert, through the session's revert commands, not Core's checkpoints.
                bool restored = c.Container.Resolve<Spatium.Gameplay.Session.IRevertCommands>().RevertToCheckpoint();
                c.Container.Resolve<Spatium.UI.Hud.IFlightMenu>().Close();
                Debug.Log($"PlayCapture: checkpoint_revert restored={restored}");
            });
            // The restore's advisory (gate S11: `Restored - 10 min before burn 1 (Moon)`) lives for the advisory time: caught while it is up.
            At(4.4, c =>
            {
                var alerts = c.Container.Resolve<Spatium.Gameplay.Hud.IAlertFeed>();
                Debug.Log($"PlayCapture: checkpoint_revert alert line: {(alerts.HasAlert ? alerts.Current.Kind.ToString() : "none")}");
                Capture(c, "03b_restored_advisory");
            });
            foreach (double t in new[] { 4.0, 6.0, 9.0 })
            {
                At(t, c =>
                {
                    c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle);
                    bool same = vehicle.Parts.Count == s_partsBefore && vehicle.CurrentStage == s_stageBefore && vehicle.LastStageRequestCount == s_requestsBefore;
                    Debug.Log($"PlayCapture: checkpoint_revert after the restore t+{t - 3.6:F1}s: parts {vehicle.Parts.Count}, stage {vehicle.CurrentStage}, " +
                              $"stage requests {vehicle.LastStageRequestCount} — {(same ? "as at the checkpoint (no phantom staging)" : "CHANGED")}");
                });
            }

            At(9.2, c => Capture(c, "04_after_restore"));
        }
    }
}

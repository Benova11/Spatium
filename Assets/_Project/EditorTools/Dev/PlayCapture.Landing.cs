using System;
using System.Collections.Generic;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Planning;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The flight computer's UI and landing captures (Sprint 4 T6): read-outs logged as <c>PlayCapture:</c> lines beside each shot (the
    /// HUD models' values, to compare with Core), shots taken a tick after the moment they show so the UI has drawn it, and two scenarios
    /// — <c>hard_landing</c> (the descent flown by DESCENT, the engine cut at 30 m radar altitude by the pilot: the touchdown report's
    /// cause and limit) and <c>site_target</c> (the map: the Moon's object card with <c>[Set landing site]</c>, then the site card).
    /// </summary>
    static partial class PlayCapture
    {
        const double HardLandingCutHeight = 30.0;

        static readonly List<Action<Context>> s_deferred = new List<Action<Context>>();
        static readonly List<Action<Context>> s_running = new List<Action<Context>>();
        static string s_scenario;
        static bool s_cut;
        static TouchdownReport s_reportBefore;

        /// <summary>Runs <paramref name="action"/> at the next watch tick (after the UI has drawn this one's state).</summary>
        static void Defer(Action<Context> action) => s_deferred.Add(action);

        /// <summary>Runs <paramref name="action"/> at the first watch tick at or after simulation time <paramref name="time"/>.</summary>
        static void DeferUntil(double time, Action<Context> action) =>
            Defer(c =>
            {
                if (c.Universe.Time >= time)
                {
                    action(c);
                }
                else
                {
                    DeferUntil(time, action);
                }
            });

        /// <summary>The staging prompt as the HUD words it (UX return-and-entry §3), logged beside a shot.</summary>
        static void LogPrompt(Context c, string tag)
        {
            var hud = c.Container.Resolve<IFlightHudModel>();
            var text = new Spatium.UI.Hud.StagingText(c.Container.Resolve<Spatium.UI.Formatting.IUnitFormatter>());
            StagingNext next = hud.Staging;
            text.Update(in next, hud);
            Debug.Log($"PlayCapture: prompt {tag} | SPACE  {text.Text} | kind {next.Kind} lockout {next.LockoutLeft.ToString("F1", Inv)} s confirm " +
                      $"{(next.ConfirmArmed ? "armed " + next.ConfirmLeft.ToString("F1", Inv) + " s" : next.NeedsConfirm ? "needed" : "no")}");
        }

        /// <summary>
        /// A pilot's stage request written straight into the vehicle's input, as SPACE would send it, without the take-over a key press
        /// makes under a program (the capture shows the staging rule, not the take-over).
        /// </summary>
        static void InjectStageRequest(Context c)
        {
            var buffer = c.Container.Resolve<IControlInputBuffer>();
            if (c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle) && buffer.TryRead(vehicle.Id, out ControlInput input))
            {
                buffer.Write(vehicle.Id, input.WithStageRequestCount(vehicle.LastStageRequestCount + 1));
            }
        }

        static void RunDeferred(Context c)
        {
            if (s_deferred.Count == 0)
            {
                return;
            }

            s_running.Clear();
            s_running.AddRange(s_deferred);
            s_deferred.Clear();
            foreach (Action<Context> action in s_running)
            {
                action(c);
            }
        }

        /// <summary>What the HUD's models show now: the burn line, the flight computer, the landing column, the alert.</summary>
        static void LogHud(Context c, string tag)
        {
            var landing = c.Container.Resolve<ILandingHudModel>();
            var planning = c.Container.Resolve<IPlanningReadModel>();
            var alerts = c.Container.Resolve<IAlertFeed>();
            BurnReadout burn = planning.Burn;
            string Num(double v, string f = "F1") => v.ToString(f, Inv);
            Debug.Log($"PlayCapture: hud {tag} | program {c.Autopilot.Status} selection {c.Autopilot.Selection} | burn node={burn.NodeNumber} " +
                      $"ign={Num(burn.TimeToIgnition)} s planned={Num(burn.DeltaVPlanned)} remaining={Num(burn.DeltaVRemaining)} shown={Num(burn.DeltaVShown)} " +
                      $"left={Num(burn.TimeLeft)} s err={Num(burn.AttitudeError * 180 / Math.PI, "F2")} deg exec={burn.IsExecuted} firing={burn.IsFiring} " +
                      $"engage-by in {Num(burn.TimeToEngageBy)} s orient {Num(burn.OrientTime)} s");
            Debug.Log($"PlayCapture: hud {tag} | column={landing.SurfaceColumn} rdr={Num(landing.RadarAltitude)} m primary={landing.RadarPrimary} " +
                      $"vs={Num(landing.VerticalSpeed, "F2")} hs={Num(landing.HorizontalSpeed, "F2")} tti={Num(landing.TimeToImpact)} stop={(landing.StopShown ? Num(landing.StopHeight) : "hidden")} " +
                      $"stop/rdr={Num(landing.StopFraction, "F2")} {landing.StopLevel} ign={Num(landing.IgnitionIn)} xptr={landing.CrossPointer} fwd={Num(landing.ForwardSpeed, "F2")} " +
                      $"lat={Num(landing.LateralSpeed, "F2")} hvr={Num(landing.HoverTime)} legs={landing.Legs.Count}x{landing.LegsSummary} ({Num(landing.LegsSecondsLeft)} s) " +
                      $"contact={landing.Contact} landed={landing.Landed} site={(landing.HasSite ? Num(landing.Site.Range) + " m, slope " + Num(landing.Site.Slope * 180 / Math.PI) + " deg" : "none")} " +
                      $"| alert {(alerts.HasAlert ? alerts.Current.Level + ":" + alerts.Current.Kind + " code " + alerts.Current.Code + " " + Num(alerts.Current.Value, "F2") + "/" + Num(alerts.Current.Value2, "F2") : "none")}");
            Spatium.Core.Planning.NextEventLine next = c.Container.Resolve<Spatium.Gameplay.Hud.INextEventLine>().Line;
            Debug.Log($"PlayCapture: hud {tag} | next {next.Kind} in {Num(next.TimeLeft)} s at {(next.HasAltitude ? Num(next.Altitude, "F0") : "-")} m " +
                      $"stop={next.HasStop} | tti shown={Num(landing.TimeToImpactShown)} touchdown in={Num(landing.TouchdownIn)} clearance={Num(landing.StopClearance)} m");
        }

        static void HardLanding(List<Step> steps)
        {
            s_scenario = "hard_landing";
            s_cut = false;
            Descent(steps);
        }

        /// <summary>
        /// The hard-landing override (dev): in DESCENT's TERMINAL at 30 m radar altitude the pilot takes over and cuts the engine; then
        /// the scenario waits for the touchdown's report (or the loss) instead of the program's ending. True while it has the vehicle.
        /// </summary>
        static bool HardLandingCut(Context c, IVehicleReader vehicle)
        {
            if (s_scenario != "hard_landing")
            {
                return false;
            }

            var touchdowns = c.Container.Resolve<ITouchdownReader>();
            if (!s_cut)
            {
                c.Container.Resolve<ISurfaceReadouts>().TryGet(vehicle.Id, 0.0, out SurfaceReadout surface);
                if (c.Autopilot.Status.Phase != ProgramPhase.DescentTerminal || surface.RadarAltitude > HardLandingCutHeight)
                {
                    return false;
                }

                s_cut = true;
                touchdowns.TryGetLastTouchdown(vehicle.Id, out s_reportBefore);
                c.Flight.SetThrottle(0);
                Debug.Log($"PlayCapture: hard_landing engine cut by the pilot at radar {surface.RadarAltitude:F1} m, v_z {surface.VerticalSpeed:F2} m/s");
                Defer(d => { Capture(d, "01_engine_cut"); LogHud(d, "hard_landing cut"); });
                return true;
            }

            bool lost = vehicle.Situation == Situation.Destroyed;
            bool reported = touchdowns.TryGetLastTouchdown(vehicle.Id, out TouchdownReport report) && !ReferenceEquals(report, s_reportBefore);
            if (s_programStage >= 2 || (!lost && !reported))
            {
                return true;
            }

            s_programStage = 2;
            if (reported)
            {
                TouchdownMessage message = TouchdownMessages.Select(report, c.Container.Resolve<ContactSettings>().Limits);
                Debug.Log($"PlayCapture: hard_landing touchdown {report.Outcome}: sink {report.SinkRate:F2} m/s, horizontal {report.HorizontalSpeed:F2} m/s, " +
                          $"slope {report.Slope * 180 / Math.PI:F2} deg, exceeded {report.Exceeded}, settled tilt {report.SettledTilt * 180 / Math.PI:F2} deg " +
                          $"(tip {report.TipLimit * 180 / Math.PI:F1}); message cause {message.Cause} {message.Value:F2} vs limit {message.Limit:F2}, leg {message.Leg} {message.LegCause}");
            }
            else
            {
                Debug.Log("PlayCapture: hard_landing vehicle lost on contact");
            }

            Defer(d => { Capture(d, "02_hard_landing"); LogHud(d, "hard_landing touchdown"); });
            Defer(d => { Capture(d, "03_after"); LogHud(d, "hard_landing after"); EndScenario(); });
            return true;
        }

        static void SiteTarget(List<Step> steps)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });

            steps.Add(new Step { At = 0.1, Do = c => FlyRequest(c, LunarOrbitStart.Request(c.Container)) });
            At(0.6, c =>
            {
                c.Container.Resolve<IPlanningCommands>().ClearTarget();
                c.View.SetMapOpen(true);
                c.Container.Resolve<IMapFocus>().FocusBody(LunarOrbitStart.Moon);
                c.View.SetMapViewDistance(9e6);
            });
            At(1.2, c => c.Container.Resolve<IMapInteraction>().SelectBody(LunarOrbitStart.Moon));
            At(1.8, c =>
            {
                Capture(c, "01_object_card");
                var settings = c.Container.Resolve<PlanningSettingsAsset>();
                settings.TryGetSite(LunarOrbitStart.Moon.Value, out NamedLandingSite site);
                bool set = c.Container.Resolve<IPlanningCommands>().SetSiteTarget(LunarOrbitStart.Moon, site.Latitude, site.Longitude);
                c.Container.Resolve<IMapInteraction>().ClearBodySelection();
                Debug.Log($"PlayCapture: site_target set '{site.Name}' {site.Latitude * 180 / Math.PI:F2} N {site.Longitude * 180 / Math.PI:F2} E: {set}");
            });
            At(2.8, c =>
            {
                Capture(c, "02_site_card");
                var sites = c.Container.Resolve<ILandingSiteReadouts>();
                sites.TryGetTarget(c.Universe.ActiveVehicleId, out SiteReadout readout);
                var landing = c.Container.Resolve<ILandingHudModel>();
                Debug.Log($"PlayCapture: site_target Core: lat {readout.Latitude * 180 / Math.PI:F3} lon {readout.Longitude * 180 / Math.PI:F3} elevation {readout.Elevation:F0} m " +
                          $"slope {readout.Slope * 180 / Math.PI:F2} deg Sun {readout.SunElevation * 180 / Math.PI:F1} deg (at pass {landing.SiteSunAtArrival * 180 / Math.PI:F1}) " +
                          $"range {readout.Range / 1000:F1} km bearing {readout.Bearing * 180 / Math.PI:F1} deg crossrange {readout.CrossrangeNextPass / 1000:F2} km " +
                          $"pass in {readout.TimeNextPass - c.Universe.Time:F0} s; HUD model site={landing.HasSite} level {landing.SiteSlopeLevel}");
                c.Container.Resolve<IMapFocus>().FocusVehicle();
                c.View.SetMapViewDistance(2.5e6);
            });
            At(3.8, c => Capture(c, "03_site_marker_vehicle_focus"));
            At(4.0, c =>
            {
                c.View.SetMapOpen(false);
                c.Camera.SetOrbit(180f, 10f, 60f);
            });
            At(5.0, c => { Capture(c, "04_flight_site_row"); LogHud(c, "site_target flight"); });
        }
    }
}

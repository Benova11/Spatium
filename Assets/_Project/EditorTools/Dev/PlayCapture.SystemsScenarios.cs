using System;
using System.Collections.Generic;
using Spatium.Core.Flight;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Hud;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The living vehicle's failure cases in game (S6 T6; UX living-vehicle §6, brief §8), each beside Core's LongRun timeline:
    /// <list type="bullet">
    /// <item><c>systems_wings_stowed</c>: <c>mission_moon</c> to TLI cut-off, the wings left stowed, then the coast at the highest warp the player
    /// asks for — every warp stop Core makes captured with its reason, the alert line and the systems; the bus dies (Core ≈ T+5.66 h), CO₂
    /// climbs, the crew is lost (Core ≈ T+10.39 h with the 3 m³ cabin): the crew-lost panel.</item>
    /// <item><c>systems_early_separation</c>: <c>mission_round_trip</c> with the return stage dropped at EI − 5 h (the two presses and the §6.2
    /// warning), the capsule's bus dying before the interface.</item>
    /// <item><c>systems_tight_deadband</c>: <c>mission_round_trip</c> with the dead-band at 0.1° after TEI (<c>Alt+B</c> twice), warp to the RCS stops.</item>
    /// </list>
    /// </summary>
    static partial class PlayCapture
    {
        /// <summary>The failure's coast after TLI (wings stowed) instead of the mission's outbound legs.</summary>
        static bool s_wingsStowedCase;

        /// <summary>The return stage's jettison lead in the round trip, s (nominal: the EI − 15 min the LongRun flies).</summary>
        static double s_jettisonLead = 900.0;

        /// <summary>Dead-band steps (Alt+B presses) after TEI in the round trip (0 nominal; 2 → 0.1° TIGHT).</summary>
        static int s_returnDeadBandPresses;

        static int s_stopCount, s_resumeFrame, s_failureShots;
        static double s_lastWarp, s_coastEnd;
        static bool s_busDeadShot, s_panelShot, s_failureDone, s_earlyJettisoned, s_earlyPressed;

        /// <summary>
        /// §6.2: warp to EI − the early lead, then SPACE (arms the drop: the capsule's power verdict in the prompt), SPACE again; the coast to the
        /// interface follows on the capsule's battery.
        /// </summary>
        static void EarlyJettison(Context c)
        {
            if (!s_earlyPressed)
            {
                if (!WarpToward(c, s_interface - s_jettisonLead))
                {
                    return;
                }

                c.Warp.SetRate(1);
                s_earlyPressed = true;
                SystemsLeg(c, "return coast to the early jettison");
                Capture(c, "30_separation_prompt_early");
                LogPrompt(c, "systems early jettison");
                c.Flight.RequestStage();
                s_pilotPresses++;
                Defer(d => Defer(e =>
                {
                    Capture(e, "30a_separation_armed_verdict");
                    LogPrompt(e, "systems early jettison armed (the verdict)");
                    var verdict = e.Container.Resolve<ISeparationVerdictModel>().Verdict;
                    Debug.Log($"PlayCapture: systems early separation verdict {verdict.Kind}, dead {verdict.DeadBeforeInterface / 60:F0} min before EI at EI {e.Universe.Time - s_interface:F0} s");
                    if (e.Container.Resolve<IFlightHudModel>().Staging.ConfirmArmed)
                    {
                        e.Flight.RequestStage();
                        s_pilotPresses++;
                        s_confirmPresses++;
                    }

                    Defer(f => Defer(g =>
                    {
                        Capture(g, "30c_capsule_alone");
                        Debug.Log($"PlayCapture: systems capsule alone at EI {g.Universe.Time - s_interface:F0} s; {AlertLine(g)}; {SystemsState(g)}");
                        s_earlyJettisoned = true;
                    }));
                }));
            }
        }

        /// <summary>systems_tight_deadband (§6.3): <c>Alt+B</c> pressed on the return coast until the chip reads 0.1 TIGHT.</summary>
        static void TightenDeadBand(Context c)
        {
            for (int i = 0; i < s_returnDeadBandPresses; i++)
            {
                SystemsControls(c).CycleDeadBand();
            }

            if (s_returnDeadBandPresses > 0)
            {
                Debug.Log($"PlayCapture: systems dead-band set to {SystemsControls(c).DeadBand * 180 / Math.PI:F1} deg after TEI at {SystemsMet(c)}");
                Defer(d => Defer(e => Defer(f => { Capture(f, "28a_deadband_tight"); LogHud(f, "systems tight dead-band"); })));
            }
        }

        static void SystemsWingsStowed(List<Step> steps)
        {
            s_wingsStowedCase = true;
            s_busMustLive = false;
            MissionMoon(steps);
        }

        static void SystemsEarlySeparation(List<Step> steps)
        {
            s_jettisonLead = 5 * 3600.0;
            s_busMustLive = false;
            MissionRoundTrip(steps);
        }

        static void SystemsTightDeadBand(List<Step> steps)
        {
            s_returnDeadBandPresses = 2;
            MissionRoundTrip(steps);
        }

        /// <summary>After TLI's disposal in the wings-stowed case: the coast to the loss, under warp, each stop captured.</summary>
        static void BeginFailureCoast(Context c)
        {
            s_stopCount = 0;
            s_failureShots = 0;
            s_lastWarp = 1;
            s_resumeFrame = Time.frameCount + 30;
            s_busDeadShot = s_panelShot = s_failureDone = false;
            s_coastEnd = c.Universe.Time + 30 * 3600.0;
            c.Flight.SetHoldMode(AttitudeMode.StabilityAssist);
            Debug.Log($"PlayCapture: systems wings left stowed after TLI at {SystemsMet(c)}: {SystemsState(c)}; {AlertLine(c)}");
            Defer(d => { Capture(d, "10_tli_cutoff_wings_stowed"); LogHud(d, "systems_wings_stowed cut-off"); });
            Defer(d => { SystemsControls(d).ToggleExpanded(); Defer(e => { Capture(e, "11_systems_expanded"); SystemsControls(e).ToggleExpanded(); }); });
            s_hold = FailureCoastFrame;
        }

        /// <summary>The coast: warp asked for again after every stop; a frame and a line at each; the loss panel ends it.</summary>
        static bool FailureCoastFrame(Context c)
        {
            if (Time.frameCount == s_missionFrame)
            {
                return true;
            }

            s_missionFrame = Time.frameCount;
            RunDeferred(c);
            if (s_failureDone)
            {
                return false;
            }

            if (!c.Universe.TryGetActiveVehicle(out IVehicleReader _))
            {
                return true;
            }

            SystemsSample(c);
            var crew = c.Container.Resolve<ICrewLostModel>();
            if (crew.Shown)
            {
                if (!s_panelShot)
                {
                    s_panelShot = true;
                    Debug.Log($"PlayCapture: systems crew lost at {SystemsMet(c)} (lost {MissionMet(crew.LostAt)}, bus dead {MissionMet(crew.BusDeadAt)} cause {crew.BusCause}, " +
                              $"removal stopped {MissionMet(crew.RemovalStoppedAt)}); {SystemsState(c)}");
                    c.Warp.SetRate(1);
                    Defer(d => Defer(e => { Capture(e, "90_crew_lost_panel"); LogHud(e, "systems crew lost"); s_failureDone = true; }));
                }

                return true;
            }

            var power = c.Container.Resolve<ISystemsReadModel>();
            if (!s_busDeadShot && power.HasPower && !power.Power.BusUp)
            {
                s_busDeadShot = true;
                Debug.Log($"PlayCapture: systems bus dead at {SystemsMet(c)}; {AlertLine(c)}");
                Defer(d => { Capture(d, "50_bus_dead"); c.Container.Resolve<ICameraModeCommands>().Select(CameraMode.Cockpit); });
                Defer(d => Defer(e => { Capture(e, "51_bus_dead_cockpit"); e.Container.Resolve<ICameraModeCommands>().Select(CameraMode.Chase); }));
            }

            double rate = c.Container.Resolve<ISimulationClock>().WarpRate;
            if (s_lastWarp > 1.5 && rate <= 1.0001)
            {
                s_stopCount++;
                var reason = c.Container.Resolve<IWarpStopReason>();
                Debug.Log($"PlayCapture: systems stop {s_stopCount} at {SystemsMet(c)}: reason {(reason.Active ? reason.Reason.ToString() + " " + reason.Level : "none")}; " +
                          $"{AlertLine(c)}; {SystemsState(c)}");
                int n = s_stopCount;
                Defer(d => Capture(d, $"{20 + n:D2}_warp_stop_{n}"));
                s_resumeFrame = Time.frameCount + 4;
            }

            s_lastWarp = rate;
            if (rate <= 1.0001 && Time.frameCount >= s_resumeFrame)
            {
                c.Warp.SetRate(100000);
            }

            if (c.Universe.Time > s_coastEnd)
            {
                throw new InvalidOperationException($"PlayCapture: systems_wings_stowed: no crew loss by {SystemsMet(c)}; {SystemsState(c)}");
            }

            return true;
        }

        static int s_hudStage;
        static double s_hudAt;

        /// <summary>
        /// <c>systems_hud</c> (UX living-vehicle §2–§4, §9): the LV-9 lander stack in a 100 km lunar orbit — the collapsed line, the wings and
        /// antenna deploying (Alt+U / Alt+H: the source row pinned, warp capped), F6 expanded, the SUN hold, the eclipse entry and the LOS behind the
        /// Moon at 100× (rows pinned, the next: line), the orbit minimum at 1 000×, the dead-band chip at 0.1 TIGHT, the map and the cockpit page.
        /// </summary>
        static void SystemsHud(List<Step> steps)
        {
            steps.Add(new Step { At = 0.1, Do = c => FlyRequest(c, LunarOrbitStart.Request(c.Container)) });
            steps.Add(new Step { At = 0.6, Do = c =>
            {
                c.Camera.SetOrbit(150f, 12f, 120f);
                c.Flight.SetThrottle(0);
                Commands(c).DeleteNode(LunarOrbitStart.DeorbitNode);
                s_hudStage = 0;
                s_missionFrame = -1;
                s_liftOff = c.Universe.Time;
                s_holdAt = 0.6;
                s_hold = SystemsHudFrame;
            } });
            // A step after the hold keeps the scenario open while the hold runs (its time stands still meanwhile).
            steps.Add(new Step { At = 0.7, Do = c => Debug.Log($"PlayCapture: systems_hud end at {SystemsMet(c)}") });
        }

        static bool SystemsHudFrame(Context c)
        {
            if (Time.frameCount == s_missionFrame)
            {
                return true;
            }

            s_missionFrame = Time.frameCount;
            RunDeferred(c);
            var model = c.Container.Resolve<ISystemsReadModel>();
            if (!model.HasVehicle)
            {
                return true;
            }

            switch (s_hudStage)
            {
                case 0:
                    Debug.Log($"PlayCapture: systems_hud start: {SystemsState(c)}");
                    Capture(c, "00_collapsed_llo_stowed");
                    DeployForCoast(c);
                    s_hudAt = c.Universe.Time;
                    s_hudStage = 1;
                    break;
                case 1:
                    c.Warp.SetRate(1000);
                    if (c.Universe.Time > s_hudAt + 5)
                    {
                        Capture(c, "01_wings_deploying_pinned");
                        Debug.Log($"PlayCapture: systems_hud deploying: warp {c.Container.Resolve<ISimulationClock>().WarpRate}; {SystemsState(c)}");
                        s_hudStage = 2;
                    }

                    break;
                case 2:
                    if (model.HasAppendages && model.Appendages.Wings.Deployed == model.Appendages.Wings.Count && !model.Appendages.Antenna.Moving)
                    {
                        c.Warp.SetRate(1);
                        SystemsControls(c).ToggleExpanded();
                        Defer(d => Capture(d, "02_expanded_sun_hold"));
                        Defer(d => { LogHud(d, "systems_hud expanded"); SystemsControls(d).ToggleExpanded(); });
                        s_hudStage = 3;
                    }

                    break;
                case 3:
                    // To the shadow at 100x (the pins' ceiling): the source row pins, the next: line names the sunrise.
                    c.Warp.SetRate(100);
                    if (model.HasPower && model.Power.InShadow)
                    {
                        c.Warp.SetRate(1);
                        Defer(d => Capture(d, "03_eclipse_entry_pinned"));
                        Defer(d => Debug.Log($"PlayCapture: systems_hud shadow at {SystemsMet(d)}; {AlertLine(d)}; {SystemsState(d)}"));
                        s_hudStage = 4;
                    }

                    break;
                case 4:
                    c.Warp.SetRate(100);
                    if (model.HasComms && model.Comms.Link.Tier == Spatium.Core.Comms.LinkTier.None)
                    {
                        c.Warp.SetRate(1);
                        Defer(d => Capture(d, "04_los_behind_the_moon"));
                        Defer(d => Debug.Log($"PlayCapture: systems_hud LOS at {SystemsMet(d)}; {AlertLine(d)}; {SystemsState(d)}"));
                        s_hudStage = 5;
                    }

                    break;
                case 5:
                    // 1 000x: the per-orbit minimum, no LOS/AOS advisories after the first.
                    c.Warp.SetRate(1000);
                    SystemsControls(c).ToggleExpanded();
                    Defer(d => Capture(d, "05_orbit_minimum_1000x"));
                    s_hudStage = 6;
                    s_hudAt = c.Universe.Time;
                    break;
                case 6:
                    c.Warp.SetRate(1000);
                    if (c.Universe.Time > s_hudAt + 3 * 7068)
                    {
                        Capture(c, "06_three_orbits_later_1000x");
                        Debug.Log($"PlayCapture: systems_hud after three orbits at 1000x: {AlertLine(c)}; {SystemsState(c)}");
                        c.Warp.SetRate(1);
                        SystemsControls(c).CycleDeadBand();
                        SystemsControls(c).CycleDeadBand();
                        Defer(d => Defer(e => Defer(f => { Capture(f, "07_deadband_tight"); LogHud(f, "systems_hud tight"); })));
                        s_hudStage = 7;
                        s_hudAt = c.Universe.Time;
                    }

                    break;
                case 7:
                    if (c.Universe.Time > s_hudAt + 2)
                    {
                        SystemsControls(c).CycleDeadBand();
                        SystemsControls(c).CycleDeadBand();
                        c.View.SetMapOpen(true);
                        Defer(d => Defer(e => Capture(e, "08_map_systems")));
                        Defer(d => Defer(e => Defer(f => { f.View.SetMapOpen(false); f.Container.Resolve<ICameraModeCommands>().Select(CameraMode.Cockpit); })));
                        Defer(d => Defer(e => Defer(f => Defer(g => Defer(h => Defer(i => { Capture(i, "09_cockpit_systems_page"); s_hudStage = 9; }))))));
                        s_hudStage = 8;
                    }

                    break;
                case 9:
                    Debug.Log($"PlayCapture: systems_hud done: {SystemsState(c)}");
                    return false;
            }

            return true;
        }
    }
}

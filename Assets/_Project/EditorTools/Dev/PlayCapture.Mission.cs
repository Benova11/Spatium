using System;
using System.Collections.Generic;
using System.Text;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// <c>mission_moon</c> (Sprint 4 T8): the end-to-end LongRun's mission in the game — the stock LV-9 on the pad at the game's start,
    /// warped to the launch window (Core's <see cref="ILaunchWindowCalculator"/>, chosen as the LongRun chooses it), the ascent program,
    /// the free-return TLI by EXEC with SPACE at its STAGE prompts, the third stage dropped, the MCC by EXEC, <c>;</c> to the SOI change,
    /// LOI by EXEC, the wait in lunar orbit for the pass over the site, the deorbit by EXEC and DESCENT to the ground. Everything goes
    /// through the game's commands (<see cref="Spatium.Gameplay.Flight.IAutopilot"/>, <see cref="IPlanningCommands"/>, the flight and warp
    /// commands); the nodes come from Core's outbound planners (S5 T8: the LongRun's solvers, one home — <see cref="IFreeReturnPlanner"/>,
    /// <see cref="IArrivalCorrectionPlanner"/>, <see cref="ISitePassPlanner"/>, <see cref="ILunarLaunchPlanner"/>). A per-frame driver (the scenario's hold)
    /// flies it; <c>PlayCapture: mission_moon</c> lines carry the same per-leg numbers as the LongRun's report.
    /// </summary>
    static partial class PlayCapture
    {
        enum MissionStage
        {
            Plan, PadWarp, Ascent, PlanTli, Tli, Disposal, PlanCorrection, WarpCorrection, Correction, Coast, WarpLoi, Loi, Phasing, WarpDeorbit, Deorbit,
            Descent, Done,
        }

        /// <summary>The LongRun's pilot: engage this long before lift-off and before a node's ignition; react this long at STAGE.</summary>
        const double MissionEngageLead = 2.76, MissionOrientLead = 1200.0, MissionReaction = 0.5, MissionCorrectionAfter = 86400.0;

        /// <summary>Fixed steps after the session's clock base before the plan is made (12 s at 0.02 s: past any start-up delay of the driver).</summary>
        const long MissionPlanAfterSteps = 600;

        static MissionStage s_mission;
        static LaunchWindow s_window;
        static EncounterArrival s_arrival;
        static SitePass s_pass;
        static double s_sunAim, s_landingAim, s_liftOff = double.NaN, s_legStart, s_planned, s_stagePressedAt = double.NegativeInfinity, s_tliEnd;
        static double s_terrainAt = double.NaN, s_wallStart;
        static int s_missionNode, s_missionFrame = -1, s_shotStage, s_disposalPresses, s_pilotPresses, s_confirmPresses;
        static bool s_maxQShot, s_ignitionShot;
        static Vector3d s_sensedAtBurn;
        static ProgramPhase s_missionPhase;

        static void MissionMoon(List<Step> steps)
        {
            steps.Add(new Step { At = 0.1, Do = c => FlyStock(c, "lv9") });
            steps.Add(new Step { At = 0.6, Do = c =>
            {
                // Fresh state whatever the domain-reload setting.
                s_mission = MissionStage.Plan;
                s_liftOff = double.NaN;
                s_terrainAt = double.NaN;
                s_maxQShot = false;
                s_stagePressedAt = double.NegativeInfinity;
                s_missionFrame = -1;
                s_wallStart = Time.realtimeSinceStartupAsDouble;
                s_legSocMin = s_legSocMax = double.NaN;
                s_holdAt = 0.6;
                s_hold = MissionFrame;
            } });
            steps.Add(new Step { At = 0.7, Do = c => Debug.Log($"PlayCapture: mission_moon wall {(Time.realtimeSinceStartupAsDouble - s_wallStart) / 60:F1} min") });
        }

        /// <summary>The per-frame driver (the scenario's hold): one action per rendered frame; false once the mission is over.</summary>
        static bool MissionFrame(Context c)
        {
            if (Time.frameCount == s_missionFrame)
            {
                return true;
            }

            s_missionFrame = Time.frameCount;
            RunDeferred(c);
            if (!c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                return true;
            }

            SystemsSample(c);

            if (double.IsNaN(s_terrainAt) && c.Container.Resolve<IHeightFieldSource>().TryGet(ParkingOrbitStart.Moon, out _))
            {
                s_terrainAt = c.Universe.Time;
                Mission(c, $"terrain the Moon's field committed at {MissionMet(c.Universe.Time)}");
            }

            switch (s_mission)
            {
                case MissionStage.Plan:
                    // S6 T11, determinism: plan on the first frame a fixed number of steps after the session's clock base (the pad at
                    // ×1 since the session opened), not at a scenario time — that counts from when this driver noticed the session,
                    // a wall-clock-dependent number of frames after it opened, and shifted every later frame against the steps.
                    var universe = c.Container.Resolve<UniverseState>();
                    if (universe.FixedStepsSinceBase >= MissionPlanAfterSteps)
                    {
                        Mission(c, $"plan at step {universe.FixedStepsSinceBase} after the clock base (gate {MissionPlanAfterSteps}), " +
                                   $"t={universe.Time.ToString("R", Inv)} hash {c.Container.Resolve<IStateHasher>().Hash(universe):X16}");
                        PlanMission(c);
                    }

                    break;
                case MissionStage.PadWarp:
                    if (WarpToward(c, s_window.LaunchTime - MissionEngageLead))
                    {
                        c.Camera.SetOrbit(140f, 8f, 480f);
                        c.Autopilot.EngageAscent();
                        s_legStart = c.Universe.Time;
                        s_shotStage = 0;
                        Mission(c, $"pad engaged the ascent at {(c.Universe.Time - s_window.LaunchTime):+0.00;-0.00} s from the window; {vehicle.Situation}");
                        s_mission = MissionStage.Ascent;
                    }

                    break;
                case MissionStage.Ascent:
                    MissionAscent(c, vehicle);
                    break;
                case MissionStage.PlanTli:
                    MissionTli(c, vehicle);
                    break;
                case MissionStage.Tli:
                case MissionStage.Correction:
                case MissionStage.Loi:
                case MissionStage.Deorbit:
                    MissionExec(c, vehicle);
                    break;
                case MissionStage.Disposal:
                    MissionDisposal(c, vehicle);
                    break;
                case MissionStage.PlanCorrection:
                    MissionCorrection(c, vehicle);
                    break;
                case MissionStage.WarpCorrection:
                case MissionStage.WarpLoi:
                case MissionStage.WarpDeorbit:
                    if (WarpToward(c, c.Container.Resolve<INodeBurnTiming>().IgnitionTime(vehicle.Id, 0) - MissionOrientLead))
                    {
                        MissionEngageExec(c, vehicle);
                        s_mission = s_mission + 1;
                    }

                    break;
                case MissionStage.Coast:
                    MissionCoast(c, vehicle);
                    break;
                case MissionStage.Phasing:
                    MissionPhasing(c, vehicle);
                    break;
                case MissionStage.Descent:
                    MissionDescent(c, vehicle);
                    break;
            }

            return s_mission != MissionStage.Done;
        }

        static void PlanMission(Context c)
        {
            var log = new StringBuilder();
            var site = c.Container.Resolve<ILaunchSite>();
            var tried = new List<LaunchCandidate>();
            bool found = c.Container.Resolve<ILunarLaunchPlanner>().Plan(site, MoonSite, c.Universe.Time, tried, out s_window, out s_sunAim, out _);
            foreach (LaunchCandidate candidate in tried)
            {
                if (candidate.Found)
                {
                    log.Append($" window +{(candidate.Window.LaunchTime - c.Universe.Time) / 86400:F3} d → periselene +{(candidate.Arrival.Time - c.Universe.Time) / 86400:F3} d, " +
                               $"landing {(candidate.Landing - s_sunAim) / 3600:+0.0;-0.0} h from the aim;");
                }
            }

            Mission(c, $"plan site {site.Id} {site.Location.Latitude * 180 / Math.PI:F3} N; Sun 11 deg over the site at +{(s_sunAim - c.Universe.Time) / 86400:F3} d;{log}");
            if (!found)
            {
                throw new InvalidOperationException("PlayCapture: mission_moon found no launch window.");
            }

            Mission(c, $"window lift-off +{(s_window.LaunchTime - c.Universe.Time) / 86400:F4} d after the start, Moon declination {s_window.TargetDeclination * 180 / Math.PI:F2} deg");
            c.Camera.SetOrbit(125f, 6f, 520f);
            Capture(c, "00_pad");
            s_mission = MissionStage.PadWarp;
        }

        static void MissionAscent(Context c, IVehicleReader vehicle)
        {
            double t = c.Universe.Time - s_legStart;
            if (double.IsNaN(s_liftOff) && vehicle.Situation == Situation.Flying)
            {
                s_liftOff = c.Universe.Time;
                Mission(c, $"lift-off {(s_liftOff - s_window.LaunchTime):+0.00;-0.00} s from the window");
            }

            c.Warp.SetRate(t < 20.0 ? 1 : 4);
            var hud = c.Container.Resolve<Spatium.Gameplay.Hud.IFlightHudModel>();
            if (s_shotStage == 0 && t > 9.0)
            {
                Capture(c, "01_liftoff");
                s_shotStage = 1;
            }

            if (!s_maxQShot && hud.MaxQPassed)
            {
                s_maxQShot = true;
                Capture(c, "02_max_q");
                Mission(c, $"max-Q {hud.MaxDynamicPressure / 1000:F1} kPa at T+{c.Universe.Time - s_liftOff:F0} s");
            }

            if (s_shotStage == 1 && vehicle.CurrentStage >= 3)
            {
                s_shotStage = 2;
                c.Camera.SetOrbit(140f, 12f, 330f);
                Defer(d => Capture(d, "03_staging"));
                Mission(c, $"staging S1 at T+{c.Universe.Time - s_liftOff:F0} s");
            }

            if (s_shotStage == 2 && vehicle.CurrentStage >= 5)
            {
                s_shotStage = 3;
                Defer(d => Capture(d, "04_shroud_and_second_stage"));
            }

            if (c.Autopilot.AscentCompleted)
            {
                c.Warp.SetRate(1);
                var orbits = c.Container.Resolve<IOrbitReader>();
                orbits.TryGet(vehicle.Id, out OrbitReadout orbit);
                Mission(c, $"leg ascent: orbit {orbit.Orbit.ApoapsisAltitude / 1000:F1} x {orbit.Orbit.PeriapsisAltitude / 1000:F1} km i {orbit.Orbit.Inclination * 180 / Math.PI:F3} deg " +
                           $"at T+{c.Universe.Time - s_liftOff:F0} s, stage {vehicle.CurrentStage}, {vehicle.Mass / 1000:F1} t; {StagePropellants(c, vehicle)}");
                c.Camera.SetOrbit(150f, 12f, 200f);
                Defer(d => Capture(d, "05_orbit"));
                SystemsLeg(c, "ascent");
                s_mission = MissionStage.PlanTli;
            }
        }

        static void MissionTli(Context c, IVehicleReader vehicle)
        {
            IPlanningCommands commands = Commands(c);
            commands.SetTarget(ParkingOrbitStart.Moon);
            double now = c.Universe.Time;
            if (!c.Container.Resolve<IFreeReturnPlanner>().Solve(ParkingOrbitStart.Moon, vehicle.State, now, now + Outbound(c).MinimumCoast, out double nodeTime,
                    out double deltaV, out s_arrival))
            {
                throw new InvalidOperationException("PlayCapture: mission_moon found no free return.");
            }

            s_missionNode = commands.AddNode(nodeTime).NodeId;
            commands.SetComponents(s_missionNode, deltaV, 0, 0);
            commands.EndDrag();
            commands.SelectNode(s_missionNode);
            s_planned = deltaV;
            s_tliEnd = double.NaN;
            Mission(c, $"plan TLI {deltaV:F1} m/s at {MissionMet(nodeTime)} ({nodeTime - now:F0} s on): periselene {s_arrival.Periselene / 1000:F1} km at {MissionMet(s_arrival.Time)}, " +
                       $"return perigee {s_arrival.ReturnPerigee / 1000:F1} km, free return {s_arrival.FreeReturn}");
            c.View.SetMapOpen(true);
            c.Container.Resolve<IMapFocus>().FocusBody(ParkingOrbitStart.Earth);
            c.View.SetMapViewDistance(1.25e9);
            Defer(d => { Capture(d, "06_tli_plan_map"); LogPlan(d); });
            Defer(d =>
            {
                d.View.SetMapOpen(false);
                d.Camera.SetOrbit(150f, 12f, 150f);
                MissionEngageExec(d, vehicle);
                s_mission = MissionStage.Tli;
            });
        }

        static void MissionEngageExec(Context c, IVehicleReader vehicle)
        {
            s_sensedAtBurn = vehicle.SensedDeltaV;
            c.Autopilot.Engage(FlightProgramId.Execute);
            s_missionPhase = ProgramPhase.None;
            s_ignitionShot = false;
            s_legStart = c.Universe.Time;
            s_missionNode = c.Container.Resolve<IFlightPlanReader>().PlanOf(vehicle.Id).Nodes[0].Id;
        }

        /// <summary>EXEC under way: the warp a player asks for per phase, SPACE at STAGE (after a reaction time), the leg's numbers at the end.</summary>
        static void MissionExec(Context c, IVehicleReader vehicle)
        {
            IFlightProgramReader program = vehicle.Program;
            ProgramPhase phase = c.Autopilot.Status.Phase;
            if (phase != s_missionPhase)
            {
                Mission(c, $"{s_mission} {MissionMet(c.Universe.Time)} {phase} warp {c.Container.Resolve<ISimulationClock>().WarpRate:F0} stage {vehicle.CurrentStage} {vehicle.Mass / 1000:F1} t {vehicle.Situation}");
                s_missionPhase = phase;
            }

            if (phase == ProgramPhase.ExecStage && c.Universe.Time - s_stagePressedAt >= MissionReaction)
            {
                c.Warp.SetRate(1);
                Defer(d => Capture(d, "07_tli_stage_prompt"));
                c.Flight.RequestStage();
                s_stagePressedAt = c.Universe.Time;
                s_pilotPresses++;
                Mission(c, $"{s_mission} SPACE at STAGE, stage {vehicle.CurrentStage}");
                return;
            }

            if (phase == ProgramPhase.ExecBurn && !s_ignitionShot)
            {
                s_ignitionShot = true;
                string shot = s_mission == MissionStage.Tli ? "08_tli_burn" : s_mission == MissionStage.Loi ? "13_loi_burn" : s_mission == MissionStage.Deorbit ? "15_deorbit_burn" : "10_mcc_burn";
                Defer(d => { Capture(d, shot); LogHud(d, "mission_moon " + s_mission + " BURN"); });
            }

            c.Warp.SetRate(phase == ProgramPhase.ExecWait ? 100000 : phase == ProgramPhase.ExecStage ? 1 : 4);
            if (program.Outcome == ProgramOutcome.None || program.Report.Program != FlightProgramId.Execute
                || program.Report.NodeId != s_missionNode && program.Outcome == ProgramOutcome.Completed)
            {
                return;
            }

            c.Warp.SetRate(1);
            ProgramReport report = program.Report;
            NodeExecutionMemory memory = program.Execution;
            double used = (vehicle.SensedDeltaV - s_sensedAtBurn).Magnitude;
            Mission(c, $"leg {s_mission}: {program.Outcome} at {MissionMet(c.Universe.Time)}, used {used:F1} m/s, remaining {report.Value1 * 1000:F1} mm/s (vector {report.Value2 * 1000:F0} mm/s), " +
                       $"orbit {Apsides(c, vehicle)}; {StagePropellants(c, vehicle)}");
            switch (s_mission)
            {
                case MissionStage.Tli:
                    SystemsLeg(c, "TLI");
                    s_tliEnd = c.Universe.Time;
                    s_disposalPresses = 0;
                    s_mission = MissionStage.Disposal;
                    break;
                case MissionStage.Correction:
                    SystemsLeg(c, "MCC");
                    DeployForCoast(c);
                    Defer(d => Capture(d, "11_coast"));
                    MissionLoi(c, vehicle);
                    s_mission = MissionStage.Coast;
                    break;
                case MissionStage.Loi:
                    SystemsLeg(c, "LOI");
                    DeployForCoast(c);
                    Defer(d =>
                    {
                        Capture(d, "14_lunar_orbit");
                        LogPrompt(d, "mission lunar orbit");
                        // Gate B1 proof: one SPACE in lunar orbit only arms the drop of the fuelled descent stage, and the arm lapses.
                        InjectStageRequest(d);
                        Defer(e =>
                        {
                            Capture(e, "14b_drop_armed");
                            LogPrompt(e, "mission lunar orbit after one SPACE");
                            DeferUntil(e.Universe.Time + StagingSettings.Default.ConfirmWindow + 0.3, f =>
                            {
                                Capture(f, "14c_drop_lapsed");
                                LogPrompt(f, "mission lunar orbit after the confirm window");
                                Mission(f, $"lunar orbit SPACE once: vehicles {f.Universe.Vehicles.Count}, stage " +
                                           $"{(f.Universe.TryGetActiveVehicle(out IVehicleReader v) ? v.CurrentStage : -1)} (nothing dropped)");
                            });
                        });
                    });
                    s_mission = MissionStage.Phasing;
                    break;
                case MissionStage.Deorbit:
                    SystemsLeg(c, "lunar orbit and deorbit");
                    // Brief §8: stowed for PDI → touchdown.
                    StowAll(c);
                    c.Autopilot.Engage(FlightProgramId.Descent);
                    s_missionPhase = ProgramPhase.None;
                    s_shotStage = 0;
                    s_mission = MissionStage.Descent;
                    break;
            }
        }

        /// <summary>The third stage dropped (RM §2.4: its third ignition is disposal; the descent stage flies MCC): decoupler, then the descent engine.</summary>
        static void MissionDisposal(Context c, IVehicleReader vehicle)
        {
            c.Flight.SetThrottle(0);
            if (c.Universe.Time - s_stagePressedAt < MissionReaction)
            {
                return;
            }

            if (s_disposalPresses < 2)
            {
                StagingNext next = c.Container.Resolve<IFlightHudModel>().Staging;
                if (next.Locked)
                {
                    return;
                }

                // Gate B1: dropping S7 TLI with usable propellant asks twice — the first press arms (`again to drop …`), the second drops.
                c.Flight.RequestStage();
                s_stagePressedAt = c.Universe.Time;
                s_pilotPresses++;
                if (next.ConfirmArmed)
                {
                    // The second press completes the drop the first one armed: one step of the disposal done.
                    s_confirmPresses++;
                    s_disposalPresses++;
                    Mission(c, "disposal: SPACE again (confirm-to-drop)");
                }
                else
                {
                    s_disposalPresses++;
                    if (next.NeedsConfirm)
                    {
                        Defer(d => { Capture(d, "09a_disposal_armed"); LogPrompt(d, "mission disposal armed"); });
                        s_disposalPresses--;
                    }
                }

                return;
            }

            Mission(c, $"leg disposal: stage {vehicle.CurrentStage}, {vehicle.Parts.Count} parts, {vehicle.Mass / 1000:F2} t; {StagePropellants(c, vehicle)}");
            Defer(d => Capture(d, "09_third_stage_dropped"));
            // Brief §8: the wings and the antenna out after TLI (Alt+U, Alt+H), then the SUN hold for the coast.
            SystemsLeg(c, "disposal");
            if (s_wingsStowedCase)
            {
                // systems_wings_stowed (§6.1): the pilot forgets Alt+U; the coast to the loss takes over the frame.
                BeginFailureCoast(c);
                return;
            }

            DeployForCoast(c);
            s_mission = MissionStage.PlanCorrection;
        }

        static void MissionCorrection(Context c, IVehicleReader vehicle)
        {
            double at = s_tliEnd + MissionCorrectionAfter;
            OutboundPlanningSettings outbound = Outbound(c);
            s_landingAim = Math.Max(s_arrival.Time + outbound.MinimumStay, Math.Min(s_arrival.Time + outbound.MaximumStay, s_sunAim));
            EncounterArrival before = MoonEncounter(c, vehicle);
            Vector3d pnr = c.Container.Resolve<IArrivalCorrectionPlanner>().Correct(vehicle.State, c.Universe.Time, at, s_arrival.Time, MoonSite, s_landingAim,
                out EncounterArrival corrected);
            IPlanningCommands commands = Commands(c);
            int node = commands.AddNode(at).NodeId;
            commands.SetComponents(node, pnr.X, pnr.Y, pnr.Z);
            commands.EndDrag();
            s_planned = pnr.Magnitude;
            Mission(c, $"plan MCC P {pnr.X:F2} N {pnr.Y:F2} R {pnr.Z:F2} m/s at {MissionMet(at)}: periselene {before.Periselene / 1000:F0} -> {corrected.Periselene / 1000:F1} km, " +
                       $"free return {corrected.FreeReturn}, plane over the site at {MissionMet(s_landingAim)}");
            s_mission = MissionStage.WarpCorrection;
        }

        /// <summary>LOI planned at periselene (a node beyond the SOI change), then <c>;</c> to the next event: the SOI change.</summary>
        static void MissionLoi(Context c, IVehicleReader vehicle)
        {
            s_arrival = MoonEncounter(c, vehicle);
            CelestialBodyDefinition moon = c.Container.Resolve<IBodyCatalog>().Get(ParkingOrbitStart.Moon);
            double rp = moon.Radius + s_arrival.Periselene;
            double loi = -(s_arrival.Speed - Math.Sqrt(moon.GravitationalParameter / rp));
            IPlanningCommands commands = Commands(c);
            int node = commands.AddNode(s_arrival.Time).NodeId;
            commands.SetComponents(node, loi, 0, 0);
            commands.EndDrag();
            s_planned = -loi;
            Mission(c, $"after MCC: periselene {s_arrival.Periselene / 1000:F1} km at {MissionMet(s_arrival.Time)}, free return {s_arrival.FreeReturn} " +
                       $"(return perigee {s_arrival.ReturnPerigee / 1000:F0} km); plan LOI {loi:F1} m/s at periselene; warp to next event={commands.WarpToNextEvent()}");
        }

        static void MissionCoast(Context c, IVehicleReader vehicle)
        {
            var warpTo = c.Container.Resolve<IWarpToEvent>();
            if (vehicle.ReferenceBody == ParkingOrbitStart.Moon && !warpTo.IsActive)
            {
                c.Camera.SetOrbit(160f, 10f, 120f);
                Defer(d => Capture(d, "12_soi_change"));
                Mission(c, $"leg coast: reference {vehicle.ReferenceBody} at {MissionMet(c.Universe.Time)}");
                SystemsLeg(c, "translunar coast");
                s_mission = MissionStage.WarpLoi;
            }
            else if (!warpTo.IsActive)
            {
                Commands(c).WarpToNextEvent();
            }
        }

        static void MissionPhasing(Context c, IVehicleReader vehicle)
        {
            Commands(c).SetSiteTarget(ParkingOrbitStart.Moon, LunarOrbitStart.SiteLatitude, LunarOrbitStart.SiteLongitude);
            CelestialBodyDefinition moon = c.Container.Resolve<IBodyCatalog>().Get(ParkingOrbitStart.Moon);
            double now = c.Universe.Time, r = vehicle.Position.Magnitude;
            double a = 1.0 / (2.0 / r - vehicle.Velocity.SqrMagnitude / moon.GravitationalParameter);
            double period = MathD.TwoPi * Math.Sqrt(a * a * a / moon.GravitationalParameter);
            double best = double.PositiveInfinity;
            OutboundPlanningSettings outbound = Outbound(c);
            var passes = c.Container.Resolve<ISitePassPlanner>();
            foreach (SitePass pass in passes.Passes(MoonSite, vehicle.State, now, outbound.MaximumStay))
            {
                double deorbit = pass.Time - outbound.DeorbitLead / MathD.TwoPi * period;
                if (deorbit < now + MissionOrientLead + 600.0 || !outbound.AcceptsLighting(pass))
                {
                    continue;
                }

                double score = Math.Abs(pass.Crossrange) / 1000.0 + Math.Abs(pass.Time - s_landingAim) / 3600.0;
                if (score < best)
                {
                    best = score;
                    s_pass = pass;
                }
            }

            if (double.IsPositiveInfinity(best))
            {
                throw new InvalidOperationException("PlayCapture: mission_moon found no landing pass with the Sun 7-15 deg up and behind the approach.");
            }

            double dv = passes.Deorbit(ParkingOrbitStart.Moon, vehicle.State, now, s_pass.Time, out double at);
            IPlanningCommands commands = Commands(c);
            int node = commands.AddNode(at).NodeId;
            commands.SetComponents(node, dv, 0, 0);
            commands.EndDrag();
            s_planned = -dv;
            Mission(c, $"leg phasing: pass at {MissionMet(s_pass.Time)}, {(int)Math.Floor((s_pass.Time - now) / period)} orbits on, crossrange {s_pass.Crossrange / 1000:F2} km, " +
                       $"Sun {s_pass.Sun * 180 / Math.PI:F1} deg, {s_pass.SunOffTail * 180 / Math.PI:F0} deg off the tail; deorbit {dv:F2} m/s at {MissionMet(at)}");
            s_mission = MissionStage.WarpDeorbit;
        }

        static void MissionDescent(Context c, IVehicleReader vehicle)
        {
            IFlightProgramReader program = vehicle.Program;
            ProgramPhase phase = c.Autopilot.Status.Phase;
            if (phase != s_missionPhase)
            {
                Mission(c, $"Descent {MissionMet(c.Universe.Time)} {phase} warp {c.Container.Resolve<ISimulationClock>().WarpRate:F0} {vehicle.Mass / 1000:F2} t {vehicle.Situation}");
                s_missionPhase = phase;
                if (phase == ProgramPhase.DescentBraking)
                {
                    // S6 T11: the Sun over the ground below and against the track at PDI; the plane kept for the touchdown's.
                    s_pdiAt = c.Universe.Time;
                    s_pdiPlane = Vector3d.Cross(vehicle.Position, vehicle.Velocity).Normalized;
                    s_midBrakingShot = false;
                    Mission(c, $"PDI lighting: {Lighting(c, vehicle.Position, vehicle.Velocity)}");
                    Defer(d => { Capture(d, "16_pdi"); LogHud(d, "mission_moon PDI"); });
                }
                else if (phase == ProgramPhase.DescentApproach)
                {
                    Mission(c, $"high gate lighting: {Lighting(c, vehicle.Position, vehicle.Velocity)}");
                    Defer(d => Capture(d, "16c_approach"));
                }
                else if (phase == ProgramPhase.DescentTerminal)
                {
                    Defer(d => { Capture(d, "17_terminal"); LogHud(d, "mission_moon TERMINAL"); });
                }
                else if (phase == ProgramPhase.DescentContact)
                {
                    Capture(c, "18_landing");
                }
            }

            if (phase == ProgramPhase.DescentBraking && !s_midBrakingShot && c.Universe.Time - s_pdiAt >= MidBraking)
            {
                s_midBrakingShot = true;
                Mission(c, $"mid-braking lighting: {Lighting(c, vehicle.Position, vehicle.Velocity)}");
                Defer(d => Capture(d, "16b_mid_braking"));
            }

            c.Warp.SetRate(phase == ProgramPhase.DescentArmed ? 1000 : phase == ProgramPhase.DescentBraking || phase == ProgramPhase.DescentApproach ? 4 : 1);
            if (program.Outcome == ProgramOutcome.None || program.Report.Program != FlightProgramId.Descent)
            {
                return;
            }

            c.Warp.SetRate(1);
            c.Container.Resolve<ITouchdownReader>().TryGetLastTouchdown(vehicle.Id, out TouchdownReport touchdown);
            double sun = c.Container.Resolve<ILandingSiteReadouts>().SunElevation(ParkingOrbitStart.Moon, LunarOrbitStart.SiteLatitude, LunarOrbitStart.SiteLongitude, c.Universe.Time);
            // The approach over the site: the track of PDI's orbit plane there.
            var sites = c.Container.Resolve<ISitePassPlanner>();
            double tail = sites.SunOffTail(MoonSite, sites.TrackOver(MoonSite, s_pdiPlane, c.Universe.Time), c.Universe.Time);
            double heading = LandedBoomAzimuth(c, vehicle);
            Mission(c, $"leg descent: {program.Outcome} at {MissionMet(c.Universe.Time)}, {program.Report.Value2:F1} m from the site, used {program.Report.Value1:F1} m/s from PDI; " +
                       (touchdown == null ? "no touchdown" : $"sink {touchdown.SinkRate:F2} horizontal {touchdown.HorizontalSpeed:F2} m/s slope {touchdown.Slope * 180 / Math.PI:F1} deg {touchdown.Outcome}") +
                       $"; Sun {sun * 180 / Math.PI:F1} deg up, {tail * 180 / Math.PI:F1} deg off the tail; booms at azimuth {heading * 180 / Math.PI:F1} deg; " +
                       $"{vehicle.Mass / 1000:F2} t; {StagePropellants(c, vehicle)}");
            SystemsLeg(c, "descent");
            s_touchdownAt = c.Universe.Time;
            s_touchdownStep = c.Container.Resolve<UniverseState>().StepCount;
            // Brief §8: deployed on the surface.
            DeployAll(c);
            Defer(d => { Capture(d, "19_landed"); LogHud(d, "mission_moon landed"); });
            Defer(d =>
            {
                Capture(d, "20_landed_report");
                Mission(d, $"wall {(Time.realtimeSinceStartupAsDouble - s_wallStart) / 60:F1} min");
                s_mission = MissionStage.Done;
            });
        }

        /// <summary>Mid-braking's frame this long after PDI (BRAKING lasts ≈ 520 s), s.</summary>
        const double MidBraking = 260.0;

        static double s_pdiAt, s_touchdownAt;
        static long s_touchdownStep;
        static Vector3d s_pdiPlane;
        static bool s_midBrakingShot;

        /// <summary>The Sun over the ground below <paramref name="position"/> and off the tail of the track along <paramref name="velocity"/> (Core's rule's read-out).</summary>
        static string Lighting(Context c, Vector3d position, Vector3d velocity)
        {
            double now = c.Universe.Time;
            GeodeticCoordinate below = c.Container.Resolve<IBodyFrames>().ToGeodetic(ParkingOrbitStart.Moon, position, now);
            var ground = new SurfaceSite(ParkingOrbitStart.Moon, below.Latitude, below.Longitude);
            double elevation = c.Container.Resolve<ILandingSiteReadouts>().SunElevation(ParkingOrbitStart.Moon, below.Latitude, below.Longitude, now);
            double tail = c.Container.Resolve<ISitePassPlanner>().SunOffTail(ground, velocity, now);
            double range = c.Container.Resolve<IBodyCatalog>().Get(ParkingOrbitStart.Moon).Radius *
                           Vector3d.Angle(position, c.Container.Resolve<IBodyFrames>().SurfacePosition(ParkingOrbitStart.Moon, MoonSite.Coordinate, now));
            return $"{MissionMet(now)} {range / 1000:F0} km up-range, Sun {elevation * 180 / Math.PI:F1} deg up, {tail * 180 / Math.PI:F1} deg off the tail";
        }

        /// <summary>The landed vehicle's +X (the wings' booms) as an azimuth at the site, rad from north through east.</summary>
        static double LandedBoomAzimuth(Context c, IVehicleReader vehicle)
        {
            GeodeticCoordinate below = c.Container.Resolve<IBodyFrames>().ToGeodetic(ParkingOrbitStart.Moon, vehicle.Position, c.Universe.Time);
            QuaternionD local = c.Container.Resolve<IBodyFrames>().LocalFrameToInertial(ParkingOrbitStart.Moon, below, c.Universe.Time);
            Vector3d boom = local.Inverse.Rotate(vehicle.Attitude.Rotate(Vector3d.UnitX));
            return MathD.WrapTwoPi(Math.Atan2(boom.X, boom.Y));
        }

        /// <summary>
        /// Warps toward <paramref name="time"/> as the warp-to-event presenter does (the highest rung that cannot pass it within three
        /// frames, re-asked every frame); true once there.
        /// </summary>
        static bool WarpToward(Context c, double time)
        {
            double remaining = time - c.Universe.Time;
            if (remaining <= 0.5 / 60.0)
            {
                c.Warp.SetRate(1);
                return true;
            }

            double rate = 1.0;
            foreach (double rung in c.Container.Resolve<IWarpLadder>().Rungs)
            {
                if (rung / 60.0 * 3.0 <= remaining && rung > rate)
                {
                    rate = rung;
                }
            }

            c.Warp.SetRate(rate);
            return false;
        }

        /// <summary>Propellant left per stage (the second, third, descent and return stages' sections), t.</summary>
        static string StagePropellants(Context c, IVehicleReader vehicle)
        {
            double s2 = 0, s3 = 0, d = 0, r = 0;
            foreach (IPartReader part in vehicle.Parts)
            {
                double amount = 0;
                foreach (IPartModuleReader module in part.Modules)
                {
                    amount += module is ITankModuleReader tank ? tank.Amount : 0.0;
                }

                switch (part.DefinitionId)
                {
                    case "tank_9m_l8": s2 += amount; break;
                    case "tank_3m7_l16":
                    case "tank_3m7_l6_upper": s3 += amount; break;
                    case "lander_descent_3m7": d += amount; break;
                    case "service_3m7": r += amount; break;
                }
            }

            return $"propellant S2+S1 {s2 / 1000:F2} S3 {s3 / 1000:F2} D {d / 1000:F2} R {r / 1000:F2} t";
        }

        static string Apsides(Context c, IVehicleReader vehicle)
        {
            CelestialBodyDefinition body = c.Container.Resolve<IBodyCatalog>().Get(vehicle.ReferenceBody);
            double mu = body.GravitationalParameter;
            var orbits = c.Container.Resolve<IOrbitMath>();
            OrbitalElements elements = orbits.ElementsFromState(vehicle.State, mu, c.Universe.Time);
            return $"{(orbits.ApoapsisRadius(elements) - body.Radius) / 1000:F1} x {(orbits.PeriapsisRadius(elements) - body.Radius) / 1000:F1} km about {vehicle.ReferenceBody}";
        }

        /// <summary>The landing site as Core's planners take it.</summary>
        static SurfaceSite MoonSite => new SurfaceSite(ParkingOrbitStart.Moon, LunarOrbitStart.SiteLatitude, LunarOrbitStart.SiteLongitude);

        static OutboundPlanningSettings Outbound(Context c) => c.Container.Resolve<OutboundPlanningSettings>();

        /// <summary>The Moon encounter of the vehicle's coast as it stands (no plan).</summary>
        static EncounterArrival MoonEncounter(Context c, IVehicleReader vehicle) =>
            c.Container.Resolve<IArrivalReadout>().Encounter(vehicle.ReferenceBody, vehicle.State, c.Universe.Time, Array.Empty<Spatium.Core.Prediction.ManoeuvreNode>(),
                ParkingOrbitStart.Moon, Spatium.Core.Prediction.PredictionPrecision.Fine);

        static string MissionMet(double time) => double.IsNaN(s_liftOff) ? $"t={time:F0}" : $"T+{Math.Floor((time - s_liftOff) / 86400):F0}d {TimeSpan.FromSeconds((time - s_liftOff) % 86400):hh\\:mm\\:ss}";

        static void Mission(Context c, string line) => Debug.Log("PlayCapture: mission_moon " + line);
    }
}

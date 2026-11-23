using System;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Recovery;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// <c>mission_round_trip</c>'s last legs (S5 T8): ENTRY engaged before the interface, SPACE at the PREP checklist's jettison prompt, ENTRY
    /// GUIDED through the interface, peak heating and peak g, the automatic drogues and mains, the splashdown, its report and the mission
    /// summary — the entry leg's line with Core's record (γ at the interface, peak g, the peak fluxes, ablator, reversals, miss, splash).
    /// </summary>
    static partial class PlayCapture
    {
        static double s_returnAtJettison = double.NaN, s_peakGSeen;
        static int s_entryShots;
        static bool s_jettisoned;

        static void ReturnEngageEntry(Context c, IVehicleReader vehicle)
        {
            c.Autopilot.Engage(FlightProgramId.Entry);
            c.Camera.SetOrbit(150f, 10f, 45f);
            s_jettisoned = s_earlyJettisoned;
            s_entryShots = 0;
            s_peakGSeen = 0;
            s_rtPhase = ProgramPhase.None;
            RoundTrip(c, $"ENTRY engaged at EI {c.Universe.Time - s_interface:F0} s: {c.Autopilot.Status}; {EntryLine(c)}");
            Defer(d => { Capture(d, "29_entry_prep"); LogEntry(d, "round trip prep"); });
            s_return = ReturnStage.Prep;
        }

        /// <summary>PREP: the program orients; at the LongRun's jettison lead the pilot presses SPACE at the prompt (the program never drops a stage).</summary>
        static void ReturnPrep(Context c, IVehicleReader vehicle)
        {
            c.Warp.SetRate(4);
            LogEntryPhase(c);
            var entry = c.Container.Resolve<IEntryHudModel>();
            if (!s_jettisoned && c.Universe.Time >= s_interface - s_jettisonLead && entry.StageAttached)
            {
                c.Warp.SetRate(1);
                s_returnAtJettison = Propellant(vehicle, "service_3m7");
                LogPrompt(c, "mission_round_trip jettison");
                Capture(c, "30_separation_prompt");
                SystemsLeg(c, "return coast to the jettison (EI - 15 min)");
                c.Flight.RequestStage();
                s_pilotPresses++;
                // Gate B1: the return stage holds its reserve — the first press arms (`again to drop S11 RETURN - … unused`), the second drops it
                // once the prompt reads armed (the first press is taken at the next step).
                ConfirmJettison(c.Universe.Time + StagingSettings.Default.ConfirmWindow);
                s_jettisoned = true;
                RoundTrip(c, $"SPACE at the prompt, EI {c.Universe.Time - s_interface:F0} s: return stage {s_returnAtJettison / 1000:F3} t left");
                return;
            }

            if (s_jettisoned && s_entryShots == 0 && !entry.StageAttached)
            {
                s_entryShots = 1;
                c.Camera.SetOrbit(170f, 14f, 70f);
                DeferUntil(c.Universe.Time + 8.0, d => { Capture(d, "31_separation"); LogEntry(d, "round trip separated"); });
            }

            if (s_jettisoned && c.Universe.Time >= s_interface - 30.0)
            {
                s_return = ReturnStage.Entry;
            }
        }

        /// <summary>The pilot's second SPACE once the prompt reads armed, before <paramref name="until"/> (gate B1); logs the mission's press count.</summary>
        static void ConfirmJettison(double until) =>
            Defer(d =>
            {
                if (d.Container.Resolve<IFlightHudModel>().Staging.ConfirmArmed)
                {
                    Capture(d, "30b_separation_armed");
                    LogPrompt(d, "mission_round_trip jettison armed");
                    d.Flight.RequestStage();
                    s_pilotPresses++;
                    s_confirmPresses++;
                    // The jettison is the mission's last SPACE: the count a pilot makes end to end (the ascent and lift-off are programs').
                    RoundTrip(d, $"pilot SPACE presses: {s_pilotPresses} ({s_confirmPresses} of them confirm-to-drop second presses)");
                }
                else if (d.Universe.Time < until)
                {
                    ConfirmJettison(until);
                }
                else
                {
                    RoundTrip(d, "jettison: the prompt never read armed");
                }
            });

        static void ReturnEntry(Context c, IVehicleReader vehicle)
        {
            c.Warp.SetRate(4);
            LogEntryPhase(c);
            var entry = c.Container.Resolve<IEntryHudModel>();
            var hud = c.Container.Resolve<IFlightHudModel>();
            CelestialBodyDefinition earth = c.Container.Resolve<IBodyCatalog>().Get(vehicle.ReferenceBody);
            if (double.IsNaN(s_gammaInterface) && vehicle.Position.Magnitude <= earth.Radius + earth.Atmosphere.Entry.InterfaceAltitude)
            {
                s_gammaInterface = Math.Asin(Vector3d.Dot(vehicle.Position.Normalized, vehicle.Velocity.Normalized));
                RoundTrip(c, $"interface at {MissionMet(c.Universe.Time)} ({c.Universe.Time - s_interface:+0.0;-0.0} s from the prediction): γ {s_gammaInterface * MathD.RadiansToDegrees:F3} deg, " +
                             $"{vehicle.Velocity.Magnitude:F0} m/s");
                c.Camera.SetOrbit(200f, 8f, 25f);
                Defer(d => { Capture(d, "32_interface"); LogEntry(d, "round trip interface"); });
            }

            if (vehicle.Situation == Situation.Destroyed || hud.VehicleLost)
            {
                RoundTrip(c, $"vehicle lost at {MissionMet(c.Universe.Time)}: {AlertLine(c)}");
                Defer(d => Capture(d, "37_lost"));
                s_downAt = c.Universe.Time;
                s_return = ReturnStage.Down;
                return;
            }

            s_peakFluxSeen = Math.Max(s_peakFluxSeen, entry.HeatFlux);
            s_peakGSeen = Math.Max(s_peakGSeen, entry.Acceleration);
            switch (s_entryShots)
            {
                case 1 when s_peakFluxSeen > 0.5e6 && entry.HeatFlux < 0.97 * s_peakFluxSeen:
                    EntryShot(c, "33_peak_heating", "round trip peak heating");
                    s_entryShots = 2;
                    break;
                case 2 when s_peakGSeen > 3 * G0 && entry.Acceleration < 0.95 * s_peakGSeen:
                    c.Camera.SetOrbit(160f, 4f, 22f);
                    EntryShot(c, "34_peak_g", "round trip peak g");
                    s_entryShots = 3;
                    break;
                case 3 when Out(entry, 0):
                    c.Camera.SetOrbit(200f, 10f, 45f);
                    EntryShot(c, "35_drogues", "round trip drogues");
                    s_entryShots = 4;
                    break;
                case 4 when Out(entry, 1):
                    c.Camera.SetOrbit(210f, 12f, 70f);
                    EntryShot(c, "36_mains", "round trip mains");
                    s_entryShots = 5;
                    break;
            }

            if (entry.Down)
            {
                c.Warp.SetRate(1);
                s_downAt = c.Universe.Time;
                c.Camera.SetOrbit(210f, 18f, 60f);
                EntryShot(c, "37_splash", "round trip splash");
                // Gate B9: the camera half-way through the splashdown moment's 4 s ease.
                DeferUntil(c.Universe.Time + 2.0, d => { Capture(d, "37b_splash_ease"); LogEntry(d, "round trip splash ease"); });
                s_return = ReturnStage.Down;
            }
        }

        /// <summary>Down: the splashdown report on the alert line, the leg's line, then the mission summary (UX §10.4: 4 s after).</summary>
        static void ReturnDown(Context c, IVehicleReader vehicle)
        {
            IAlertFeed alerts = c.Container.Resolve<IAlertFeed>();
            if (s_entryShots < 6 && (alerts.HasAlert && alerts.Current.Kind == AlertKind.Splashdown || c.Universe.Time > s_downAt + 3.0))
            {
                s_entryShots = 6;
                Capture(c, "38_splashdown_report");
                LogEntry(c, "round trip report");
                ReportEntryLeg(c, vehicle);
                return;
            }

            bool summary = c.Container.Resolve<IMissionSummaryModel>().Shown;
            if (s_entryShots == 6 && (summary || c.Universe.Time > s_downAt + 12.0))
            {
                s_entryShots = 7;
                Defer(d =>
                {
                    Capture(d, "39_mission_summary");
                    RoundTrip(d, $"mission summary shown={summary}; {AlertLine(d)}; checkpoints {CheckpointsText(d)}");
                    Spatium.Core.Mission.MissionRecord done = Record(d);
                    RoundTrip(d, $"record: launch Δv {done.LaunchDeltaV:F0}, left {done.DeltaVLeft:F0} m/s, crew {done.CrewSeats}, Sun at landing " +
                                 $"{done.LandingSunElevation * MathD.RadiansToDegrees:F1} deg, splash limit {done.SplashLimit:F1} m/s, reversals {done.EntryReversals}");
                    SystemsLeg(d, "entry to splashdown (the 4 h recovery wait is not flown in the game scenario)");
                    s_return = ReturnStage.Done;
                });
            }
        }

        static void ReportEntryLeg(Context c, IVehicleReader vehicle)
        {
            c.Container.Resolve<IEntryReadouts>().TryGet(vehicle.Id, out EntryReadout readout);
            c.Container.Resolve<Spatium.Core.Contact.ITouchdownReader>().TryGetLastTouchdown(vehicle.Id, out TouchdownReport splash);
            IFlightProgramReader program = vehicle.Program;
            EntryMemory memory = program.Entry;
            double miss = program.Report.Program == FlightProgramId.Entry ? program.Report.Value1 : double.NaN;
            double burnt = s_returnLoaded - s_returnAtJettison;
            CrewLoadReadout crew = c.Container.Resolve<IEntryHudModel>().Crew;
            RoundTrip(c, $"leg entry: ENTRY {program.Outcome}, γ at the interface {s_gammaInterface * MathD.RadiansToDegrees:F3} deg; peak {readout.PeakAcceleration / G0:F2} g; " +
                         $"peak flux {readout.PeakFlux / 1e6:F3} MW/m² (convective {readout.PeakConvectiveFlux / 1e6:F3}, radiative {readout.PeakRadiativeFlux / 1e6:F3}), load {readout.HeatLoad / 1e7:F2} kJ/cm²; " +
                         $"ablator used {readout.AblatorInitial - readout.Ablator:F1} kg; reversals {Record(c).EntryReversals} (record; ENTRY's memory {memory.Reversals} after release); miss {miss / 1000:F2} km; crew exceedances {crew.Exceedances}; " +
                         (splash == null ? "no splash" : $"splash {splash.Surface} {splash.Outcome} {splash.SinkRate:F2} m/s at {splash.Location.Latitude * MathD.RadiansToDegrees:F2}, " +
                                                         $"{splash.Location.Longitude * MathD.RadiansToDegrees:F2}") +
                         $"; mission elapsed {MissionMet(c.Universe.Time)}; return stage burnt {burnt / 1000:F3} t, left {s_returnAtJettison / 1000:F3} t = {s_returnAtJettison / burnt:P1} " +
                         $"(margin over the 10 % reserve {(s_returnAtJettison - 0.1 * burnt) / 1000:+0.000;-0.000} t)");
            Spatium.Core.Mission.MissionRecord record = Record(c);
            var legs = new System.Text.StringBuilder();
            foreach (Spatium.Core.Mission.MissionLegTotal leg in record.Legs)
            {
                legs.Append($" {leg.LegId} {leg.Used:F1}/{leg.Planned:F1} est {leg.Estimated:F1} [{string.Join(", ", leg.Stages)}] (budget {BudgetOf(c, leg.LegId):F0});");
            }

            RoundTrip(c, "record legs:" + legs);
        }

        static void LogEntryPhase(Context c)
        {
            ProgramStatus status = c.Autopilot.Status;
            if (status.Program == FlightProgramId.Entry && status.Phase != s_rtPhase)
            {
                s_rtPhase = status.Phase;
                RoundTrip(c, $"ENTRY {status.Phase} at {MissionMet(c.Universe.Time)} (EI {c.Universe.Time - s_interface:+0;-0} s) warp " +
                             $"{c.Container.Resolve<Spatium.Core.Simulation.ISimulationClock>().WarpRate:F0}");
            }
        }
    }
}

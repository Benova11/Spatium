using System;
using System.Collections.Generic;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Recovery;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Hud;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The entry captures (S5 T5; UX return-and-entry §9–§12), the capsule placed at the interface by <see cref="EntryStart"/> and flown by
    /// the scenario as a pilot would — the ENTRY hold, a constant bank set and reversed by bank-key presses, the parachutes on their
    /// barometric switch: <c>entry</c> (−6.5°, 65° bank: interface, peak heating, peak g, the reversal, drogues, mains, splash, report),
    /// <c>entry_steep</c> (−12°, lift down: the shield lost, the loss line) and <c>entry_shallow</c> (−6.0°, lift up: the skip-out). The
    /// entry column's numbers are logged as <c>PlayCapture: entry</c> lines to compare with the Core LongRun (peak 8.0 g, 2.76 MW/m²,
    /// splash 8.6 m/s).
    /// </summary>
    static partial class PlayCapture
    {
        const double G0 = PhysicalConstants.StandardGravity;
        static int s_entryStage;
        static string s_entryScenario;
        static double s_entryEnd = double.NaN;
        static bool s_shieldLostShot, s_attitudeShot;

        static double EntryFlightPathAngle(string scenario) =>
            (scenario == "entry_steep" ? -12.0 : scenario == "entry_shallow" ? -6.0 : -6.5) * MathD.DegreesToRadians;

        static double EntryBank(string scenario) => (scenario == "entry_steep" ? 180.0 : scenario == "entry_shallow" ? 0.0 : 65.0) * MathD.DegreesToRadians;

        static void Entry(List<Step> steps, string scenario)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });

            s_entryScenario = scenario;
            s_entryStage = 0;
            s_entryEnd = double.NaN;
            s_attitudeShot = false;
            s_shieldLostShot = false;
            At(0.1, c => FlyRequest(c, EntryStart.Request(c.Container)));
            At(0.3, c =>
            {
                if (scenario == "entry_guided" || scenario == "entry_backup" || scenario == "entry_spin")
                {
                    // ENTRY from its first phase (UX §9.3): the program flies the bank to the nominal range; BACKUP and SPIN by C (S5 T8).
                    c.Autopilot.Engage(FlightProgramId.Entry);
                }
                else if (scenario == "entry_apex")
                {
                    // Apex first with the attitude control off (S5 T8, UX §12's burn-through): what Core makes of it.
                    c.Flight.SetHoldMode(AttitudeMode.Free);
                }
                else
                {
                    c.Flight.SetHoldMode(AttitudeMode.Entry);
                    c.Container.Resolve<IEntryPilotCommands>().SetBank(EntryBank(scenario));
                }

                c.Camera.SetOrbit(200f, 8f, 25f);
            });
            At(0.8, c => Debug.Log($"PlayCapture: {scenario} program {c.Autopilot.Status}"));
            At(0.9, c => { Capture(c, "01_interface"); LogEntry(c, "interface"); });
            At(1.0, c => c.Warp.SetRate(4));
            for (int i = 0; i < 4800; i++)
            {
                At(1.2 + i * 0.25, WatchEntry);
            }
        }

        static void WatchEntry(Context c)
        {
            RunDeferred(c);
            if (s_entryStage >= 99 || !c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                return;
            }

            var entry = c.Container.Resolve<IEntryHudModel>();
            var hud = c.Container.Resolve<IFlightHudModel>();
            if (!double.IsNaN(s_entryEnd))
            {
                if (c.Universe.Time >= s_entryEnd && s_entryStage < 98)
                {
                    s_entryStage = 98;
                    Capture(c, "09_report");
                    LogEntry(c, "report");
                }
                else if (c.Universe.Time >= s_entryEnd + 6.0 && s_entryStage == 98)
                {
                    // The mission summary (UX §10.4; after a crew-limit exceedance, the mission's end) or what follows a loss.
                    s_entryStage = 99;
                    Capture(c, "10_after");
                    Debug.Log($"PlayCapture: {s_entryScenario} summary shown={c.Container.Resolve<IMissionSummaryModel>().Shown} crew exceedances {entry.Crew.Exceedances}");
                    LogEntry(c, "after");
                    EndScenario();
                }

                return;
            }

            ToggleToMode(c, vehicle);

            if (vehicle.Situation == Situation.Destroyed || hud.VehicleLost)
            {
                EndEntry(c, "08_lost", "lost");
                return;
            }

            if (entry.Down)
            {
                EndEntry(c, "08_splash", "splash");
                // Gate B9: the splashdown moment — CONTACT and SPLASHDOWN at once (08), the camera half-way through its 4 s ease (08b), the
                // ease done and the summary up (09_report).
                DeferUntil(c.Universe.Time + 2.0, d => { Capture(d, "08b_splash_ease"); LogEntry(d, "splash ease"); });
                return;
            }

            if (!s_attitudeShot && c.Container.Resolve<IAlertFeed>().HasAlert && c.Container.Resolve<IAlertFeed>().Current.Kind == AlertKind.ShieldOffAirflow)
            {
                // Gate B8: the §8.2 attitude warning before an apex-first loss (q > 100 Pa, the shield off the airflow).
                s_attitudeShot = true;
                EntryShot(c, "02a_attitude_warning", "attitude warning");
            }

            if (s_entryScenario == "entry_shallow" && entry.PeakAcceleration > 0.05 * G0 && hud.Altitude > 125_000 && hud.VerticalSpeed > 0)
            {
                EndEntry(c, "05_skipped_out", "skip-out");
                return;
            }

            if (!s_shieldLostShot && s_entryScenario == "entry_steep" && !entry.HasShield && entry.Column == HudColumn.Entry)
            {
                // The break-up: the shield gone (its joint broken, then its own over-flux), the loss alerts on the line.
                s_shieldLostShot = true;
                EntryShot(c, "02b_shield_lost", "shield lost");
            }

            switch (s_entryStage)
            {
                case 0 when entry.HeatFlux > 0.5e6 && entry.HeatFlux < 0.97 * PeakFlux(c, vehicle):
                    EntryShot(c, "02_peak_heating", "peak heating");
                    s_entryStage = 1;
                    break;
                case 1 when entry.PeakAcceleration > 3 * G0 && entry.Acceleration < 0.95 * entry.PeakAcceleration:
                    c.Camera.SetOrbit(160f, 4f, 22f);
                    EntryShot(c, "03_peak_g", "peak g");
                    s_entryStage = 2;
                    break;
                case 2 when hud.Altitude < 40_000 && s_entryScenario == "entry":
                    // The reversal by keys (UX §9.3): 26 presses of the bank key, 65° right to 65° left through lift up.
                    var pilot = c.Container.Resolve<IEntryPilotCommands>();
                    for (int i = 0; i < 26; i++)
                    {
                        pilot.StepBank(-1);
                    }

                    Debug.Log($"PlayCapture: entry bank reversal by 26 key presses at {hud.Altitude / 1000:F1} km: command {entry.BankCommand * MathD.RadiansToDegrees:F0} -> " +
                              $"{c.Container.Resolve<IEntryPilotState>().BankCommand * MathD.RadiansToDegrees:F0} deg");
                    double at = c.Universe.Time + 12.0;
                    DeferUntil(at, d => { Capture(d, "04_bank_reversal"); LogEntry(d, "reversed"); });
                    s_entryStage = 3;
                    break;
                case 2:
                case 3:
                    if (Out(entry, 0))
                    {
                        c.Camera.SetOrbit(200f, 10f, 45f);
                        EntryShot(c, "05_drogues", "drogues");
                        s_entryStage = 4;
                    }

                    break;
                case 4 when Out(entry, 1):
                    c.Camera.SetOrbit(210f, 12f, 70f);
                    EntryShot(c, "06_mains_reefed", "mains reefed");
                    s_entryStage = 5;
                    break;
                case 5 when entry.Chutes.Count > 1 && entry.Chutes[1].State == ParachuteCanopyState.Full && entry.Chutes[1].FillTimeLeft <= 0:
                    c.Camera.SetOrbit(210f, 18f, 90f);
                    EntryShot(c, "07_mains_open", "mains open");
                    s_entryStage = 6;
                    break;
            }
        }

        /// <summary><c>C</c> under ENTRY until it flies the scenario's mode (BACKUP, SPIN): one press a tick (the toggle is a key's edge).</summary>
        static void ToggleToMode(Context c, IVehicleReader vehicle)
        {
            EntryGuidanceMode? wanted = s_entryScenario == "entry_backup" ? EntryGuidanceMode.Backup : s_entryScenario == "entry_spin" ? EntryGuidanceMode.Spin : (EntryGuidanceMode?)null;
            if (wanted == null || !c.Container.Resolve<IEntryProgramReadouts>().TryGet(vehicle.Id, out EntryGuidanceReadout flown) || flown.Mode == wanted.Value)
            {
                return;
            }

            c.Container.Resolve<IEntryControlInput>().ToggleEntryMode();
            Debug.Log($"PlayCapture: {s_entryScenario} C pressed: flying {flown.Mode}, want {wanted}");
        }

        static bool Out(IEntryHudModel entry, int set) => entry.Chutes.Count > set && entry.Chutes[set].State != ParachuteCanopyState.Packed;

        static double PeakFlux(Context c, IVehicleReader vehicle) =>
            c.Container.Resolve<IEntryReadouts>().TryGet(vehicle.Id, out EntryReadout readout) ? readout.PeakFlux : double.NaN;

        /// <summary>A shot the next tick (the HUD has drawn this one's state), with the entry read-outs logged.</summary>
        static void EntryShot(Context c, string name, string tag) => Defer(d => { Capture(d, name); LogEntry(d, tag); });

        static void EndEntry(Context c, string shot, string tag)
        {
            c.Warp.SetRate(1);
            EntryShot(c, shot, tag);
            s_entryEnd = c.Universe.Time + 4.0;
        }

        /// <summary>The entry column's model as the HUD shows it, the current alert, and Core's record beside it.</summary>
        static void LogEntry(Context c, string tag)
        {
            var entry = c.Container.Resolve<IEntryHudModel>();
            var hud = c.Container.Resolve<IFlightHudModel>();
            var alerts = c.Container.Resolve<IAlertFeed>();
            string Num(double v, string f = "F2") => v.ToString(f, Inv);
            var text = new System.Text.StringBuilder();
            text.Append($"PlayCapture: entry {tag} | t={Num(c.Universe.Time, "F1")} alt={Num(hud.Altitude / 1000, "F1")} km v={Num(hud.SpeedSurface, "F0")} m/s ")
                .Append($"column={entry.Column} g={Num(entry.Acceleration / G0)} peak={Num(entry.PeakAcceleration / G0)} lim={Num(entry.CrewLimit / G0, "F1")} {entry.AccelerationLevel} ")
                .Append($"flux={Num(entry.HeatFlux / 1e6, "F3")} MW/m2 limit={Num(entry.FluxLimit / 1e6, "F2")} {entry.HeatLevel} load={Num(entry.HeatLoad / 1e7, "F1")} kJ/cm2 ")
                .Append($"ablator={Num(entry.Ablator, "F1")}/{Num(entry.AblatorInitial, "F0")} kg bond={Num(entry.BondTemperature, "F0")}/{Num(entry.BondLimit, "F0")} K ")
                .Append($"bank={Num(entry.Bank * MathD.RadiansToDegrees, "F1")} cmd={Num(entry.BankCommand * MathD.RadiansToDegrees, "F0")} ")
                .Append($"gamma={Num(entry.FlightPathAngle * MathD.RadiansToDegrees)} corridor={entry.CorridorShown} bankShown={entry.BankIndicatorShown} ")
                .Append($"rng={Num(entry.RangeToGo / 1000, "F0")} km armed={entry.ChutesArmed} chutes=");
            for (int i = 0; i < entry.Chutes.Count; i++)
            {
                ParachuteSetReadout set = entry.Chutes[i];
                text.Append($"{set.Name}:{set.State}:{set.FirstViolation}:{Num(set.Shape.Inflation)} ");
            }

            if (entry.Splash != null && entry.Down)
            {
                TouchdownReport r = entry.Splash;
                text.Append($"| splash {r.Surface} {r.Outcome} sink={Num(r.SinkRate)} m/s horiz={Num(r.HorizontalSpeed)} peak={Num(r.PeakAcceleration / G0)} g " +
                            $"at {Num(r.Location.Latitude * MathD.RadiansToDegrees)},{Num(r.Location.Longitude * MathD.RadiansToDegrees)} limits {Num(r.HullHardSpeed, "F0")}/{Num(r.HullDestructionSpeed, "F0")} ");
            }

            if (c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle) && c.Container.Resolve<IEntryReadouts>().TryGet(vehicle.Id, out EntryReadout core))
            {
                text.Append($"| core peak g={Num(core.PeakAcceleration / G0)} peak flux={Num(core.PeakFlux / 1e6, "F3")} ");
            }

            ProgramStatus program = hud.Program;
            if (program.IsRunning)
            {
                var words = new Spatium.UI.Hud.ProgramText(c.Container.Resolve<Spatium.UI.Formatting.IUnitFormatter>());
                words.Status(in program);
                text.Append($"| program {Spatium.UI.Hud.ProgramText.Chip(in program, hud.ProgramSelection)} '{words.StatusText}' ");
            }

            // UX gate S6 re-run C2: the next line as Core chose it, and the canopy descent's time (the splashdown estimate's source).
            Spatium.Core.Planning.NextEventLine next = c.Container.Resolve<INextEventLine>().Line;
            text.Append($"| next {next.Kind} in {Num(next.TimeLeft, "F1")} s at {(next.HasAltitude ? Num(next.Altitude, "F0") : "-")} m stop={next.HasStop} " +
                        $"canopy={Num(entry.CanopyTimeToGround, "F1")} s ");
            text.Append($"| alert {(alerts.HasAlert ? alerts.Current.Level + ":" + alerts.Current.Kind + " code " + alerts.Current.Code : "none")}");
            if (alerts.HasAlert)
            {
                var words = new Spatium.UI.Hud.AlertText(c.Container.Resolve<Spatium.UI.Formatting.IUnitFormatter>());
                HudAlert current = alerts.Current;
                words.Update(in current);
                text.Append(" '").Append(words.Text).Append('\'');
            }

            // Gate B8/B9: the panels that follow the end, and Core's record as they read it.
            var lost = c.Container.Resolve<IVehicleLostModel>();
            var moment = c.Container.Resolve<ISplashMoment>();
            Spatium.Core.Mission.MissionRecord record = c.Container.Resolve<Spatium.Core.Mission.IMissionRecordReader>().Record;
            text.Append($" | lost panel={lost.Shown} gammaEI={Num(lost.InterfaceGamma * MathD.RadiansToDegrees)} peak flux={Num(lost.Loss.PeakHeatFlux / 1e6, "F3")} ")
                .Append($"bond={Num(lost.Loss.PeakBond, "F0")}/{Num(lost.Loss.BondLimit, "F0")} | splash moment={moment.Active} {Num(moment.Since, "F1")} s ")
                .Append($"summary={c.Container.Resolve<IMissionSummaryModel>().Shown} | record progress={record.Progress} reversals={record.EntryReversals} ")
                .Append($"splash limit={Num(record.SplashLimit, "F0")}");
            Debug.Log(text.ToString());
        }
    }
}

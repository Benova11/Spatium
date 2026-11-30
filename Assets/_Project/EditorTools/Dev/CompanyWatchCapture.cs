using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Cysharp.Threading.Tasks;
using Spatium.App;
using Spatium.Company.Flight;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Core.OrbitalAssets;
using Spatium.Gameplay.Company;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Proving;
using Spatium.Gameplay.Company.Session;
using Spatium.Gameplay.Company.Watch;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Session;
using Spatium.UI.Company;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using Object = UnityEngine.Object;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The watched flight's scenario (<c>company_watch</c>, S8 T6): New company → dawn on the pad while the starting rocket is proven
    /// (the rehearsals as the count) → "Watch the launch" → the count → lift-off, max-q, staging, the nose cover, the upper stage with the
    /// margins, cut-off, the payload's release, the result → the Board with the result as its stop and the satellite in the registry.
    /// Then one flight that falls short: the same flight's record with a draw that leaves it short, put on the pad through the desk's
    /// own <see cref="IWatchDesk.Show"/> (it is not a flight of the captured year: nothing is booked). Frame times are measured over the
    /// first half-minute of the watched ascent; the scene's flight is checked against its record at cut-off (the director logs it).
    /// Scripted through the screen's own commands (<see cref="IWatchScreenCommands"/>, <see cref="IWatchCommands"/>).
    /// </summary>
    static partial class CompanyCapture
    {
        public const string WatchScenario = "company_watch";

        /// <summary>The scripted shortfall: the draw leaves the upper stage this far short of the orbit, m/s.</summary>
        const double ShortBy = 35.0;

        static readonly List<double> s_watchFrames = new List<double>();
        static bool s_watchMeasuring, s_openingSkipped;
        static int s_watchFrame = -1;
        static double s_watchFrameAt;

        static IObjectResolver Watch()
        {
            WatchLifetimeScope watch = Object.FindAnyObjectByType<WatchLifetimeScope>();
            return watch != null && watch.Container != null ? watch.Container : null;
        }

        static List<Step> BuildWatch()
        {
            var steps = new List<Step>();
            void Then(Action action, int settle, Func<bool> ready) => steps.Add(new Step { Do = action, Settle = settle, Ready = ready });
            void Shot(string name, Func<bool> ready, int settle = 12) => Then(() => CaptureWatch(name), settle, ready);
            bool Started() => Watch() != null && Watch().Resolve<ISessionGate>().IsOpen && Company() != null;
            IWatchFlight Flight() => Watch().Resolve<IWatchFlight>();
            IWatchDeskReader Desk() => Company().Resolve<IWatchDeskReader>();
            bool Phase(WatchPhase phase) => Started() && Flight().Phase == phase;
            double Beat(WatchBeatKind kind) => Flight().Beats.Count > (int)kind ? Flight().Beats[(int)kind].Time : double.NaN;
            bool Past(WatchBeatKind kind, double by) => Started() && (Flight().Phase != WatchPhase.Ascent || double.IsNaN(Beat(kind)) || Flight().MissionTime >= Beat(kind) + by);
            bool OnBoard() => Company() != null && Company().Resolve<ICompanyScreenReader>().Ready && Company().Resolve<ICompanyScreenReader>().Screen == CompanyScreen.Board
                              && Watch() == null;
            void Skip() => Watch().Resolve<IWatchCommands>().SkipToNextBeat();

            Shot("00_title_new_company", () => Entry() != null, 20);
            Then(() => Entry().Resolve<IGameFlowService>().EnterCompanyAsync(CompanyRequest.New(Seed), System.Threading.CancellationToken.None).Forget(), 2,
                () => Entry() != null);

            // Dawn on the pad: the rocket from its sheet, the proof still flying (the rehearsals as the count).
            Shot("01_dawn_on_the_pad_rehearsals_as_the_count", () => Started() && Company().Resolve<IProofActivityReader>().Current.Flights >= 3, 90);
            Then(() =>
            {
                Watch().Resolve<IWatchScreenCommands>().TypeName("Saltmarsh Launch");
                Watch().Resolve<IWatchScreenCommands>().Primary();
                Debug.Log($"PlayCapture: watch the launch — company named {Company().Resolve<Spatium.Company.Reading.ICompanyOverviewReader>().Company().Name}.");
            }, 4, Started);
            Shot("02_pad_waiting_for_the_rehearsals", () => Started() && Flight().LaunchRequested, 20);
            Shot("03_countdown", () => Phase(WatchPhase.Countdown) && Flight().MissionTime > -6, 0);
            Then(() =>
            {
                LogPlan(Desk());
                s_watchMeasuring = true;
            }, 0, () => Phase(WatchPhase.Ascent));
            Shot("04_lift_off", () => Phase(WatchPhase.Ascent) && Flight().MissionTime >= 4, 0);
            Shot("05_tower_clear_long_lens", () => Phase(WatchPhase.Ascent) && Flight().MissionTime >= 16, 0);
            Then(() =>
            {
                s_watchMeasuring = false;
                LogWatchFrames("the first 30 s of the watched ascent");
                Skip();
            }, 0, () => Phase(WatchPhase.Ascent) && Flight().MissionTime >= 30);
            Shot("06_max_q", () => Past(WatchBeatKind.MaxQ, 0.5), 0);
            Then(Skip, 30, () => Past(WatchBeatKind.MaxQ, 4));
            Shot("07_staging_onboard", () => Past(WatchBeatKind.Staging, -0.6), 0);
            Shot("08_separation_and_nose_cover", () => Past(WatchBeatKind.Staging, 1.6), 0);
            Shot("09_second_engine_nose_cover_away", () => Past(WatchBeatKind.Staging, 6), 0);
            Shot("10_upper_stage_with_the_margins", () => Past(WatchBeatKind.NoseCover, 24), 0);
            Then(() =>
            {
                Watch().Resolve<IDirectorCameraCommands>().CycleShot();
                Debug.Log($"PlayCapture: camera cycled by hand to {Watch().Resolve<IDirectorCameraCommands>().Shot}.");
            }, 2, () => Past(WatchBeatKind.NoseCover, 26));
            Shot("11_manual_camera", () => Past(WatchBeatKind.NoseCover, 28), 10);
            Then(Skip, 2, () => Past(WatchBeatKind.NoseCover, 30));
            Shot("12_last_seconds", () => Past(WatchBeatKind.CutOff, -8), 0);
            Shot("13_cut_off_in_orbit", () => Phase(WatchPhase.Orbit), 30);
            Shot("14_payload_release", () => Phase(WatchPhase.Released), 100);
            Shot("15_result_card", () => Phase(WatchPhase.Result), 30);
            Then(() =>
            {
                LogCheck(Flight());
                Watch().Resolve<IWatchScreenCommands>().Primary();
            }, 2, () => Phase(WatchPhase.Result));
            Then(() =>
            {
                LogBoard("back from the watched flight");
                LogRegistry();
            }, 30, OnBoard);
            Shot("16_board_with_the_result_as_a_stop", OnBoard, 20);

            // A flight that falls short: the opening flight's record with a draw that leaves it short, shown through the desk.
            Then(() => ShowShortfall(), 2, () => OnBoard() && Company().Resolve<IWatchDeskReader>().Stage == WatchStage.None);
            Then(() => Debug.Log("PlayCapture: the shortfall flight is on the pad."), 2, () => Started() && Desk().Stage == WatchStage.Ready);
            Then(() => LogPlan(Desk()), 0, () => Phase(WatchPhase.Ascent));
            Then(Skip, 0, () => Phase(WatchPhase.Ascent) && Flight().MissionTime >= 3);
            Then(Skip, 0, () => Past(WatchBeatKind.MaxQ, 3));
            Shot("17_short_guidance_calls_it", () => Phase(WatchPhase.Lost), 90);
            Shot("18_short_failure_card", () => Phase(WatchPhase.Result), 30);
            Then(() =>
            {
                LogCheck(Flight());
                ulong before = Company().Resolve<ICompanyStateHasher>().Hash(State());
                Watch().Resolve<IWatchScreenCommands>().Primary();
                Debug.Log($"PlayCapture: the shown shortfall booked nothing — state hash {before} before, {Company().Resolve<ICompanyStateHasher>().Hash(State())} after.");
            }, 2, () => Phase(WatchPhase.Result));
            // A part that fails: the same full load with a draw that loses the booster's engines at max-q.
            Then(() => ShowPartFailure(), 20, () => OnBoard() && Company().Resolve<IWatchDeskReader>().Stage == WatchStage.None);
            Then(() => LogPlan(Desk()), 0, () => Phase(WatchPhase.Ascent));
            Then(Skip, 0, () => Phase(WatchPhase.Ascent) && Flight().MissionTime >= 3);
            Shot("19_failure_engines_lost_at_max_q", () => Started() && Flight().PropulsionLost, 60);
            Shot("20_failure_card", () => Phase(WatchPhase.Result), 30);
            Then(() =>
            {
                LogCheck(Flight());
                Watch().Resolve<IWatchScreenCommands>().Primary();
            }, 2, () => Phase(WatchPhase.Result));
            Shot("21_board_again", OnBoard, 30);
            return steps;
        }

        /// <summary>Skips a new company's opening flight (the other company scenarios start on the Board, the proofs still flying).</summary>
        static bool SkipOpening()
        {
            if (s_openingSkipped)
            {
                return true;
            }

            IObjectResolver watch = Watch();
            if (watch == null || !watch.Resolve<ISessionGate>().IsOpen)
            {
                return false;
            }

            s_openingSkipped = true;

            watch.Resolve<IWatchCommands>().SkipToResult();
            watch.Resolve<IWatchCommands>().Continue();
            Debug.Log("PlayCapture: the opening flight skipped to its result (the orbital records follow the proof).");
            return true;
        }

        static void ShowShortfall()
        {
            IObjectResolver c = Company();
            FlightRecord flown = c.Resolve<ICompanyStateCopier>().CopyOf(State().Flights)[0];
            // A flight with little to spare: the rocket carrying what its proof was flown with, where the proof's own reserve is the nominal.
            DesignProof proof = State().Proofs.First(p => p.DestinationId == flown.DestinationId && p.Status == ProofStatus.Proven && p.DesignId == flown.DesignId);
            flown.PayloadKg = proof.DesignPayloadKg;
            flown.NominalSpeedToSpareMs = proof.ReserveMs;
            flown.NominalReserveFraction = proof.ReserveFraction;
            double share = flown.NominalSpeedToSpareMs > 0 ? flown.NominalReserveFraction / flown.NominalSpeedToSpareMs : 0;
            flown.Number = State().Flights.Count + 1;
            flown.Succeeded = false;
            flown.FailureKind = FlightFailureKind.Shortfall;
            flown.FailureBeat = FlightBeat.Orbit;
            flown.FailurePart = "upper stage";
            flown.FailureCause = "it ran out of propellant " + ShortBy.ToString("0", CultureInfo.InvariantCulture) + " m/s short of the orbit";
            flown.ActualSpeedToSpareMs = -ShortBy;
            flown.ActualReserveFraction = flown.NominalReserveFraction + (-ShortBy - flown.NominalSpeedToSpareMs) * share;
            // The day turns bad in two steps, as a resolver's draw would tell it: a little after lift-off, more after staging.
            flown.ReserveAfterLiftoff = flown.NominalReserveFraction * 0.7;
            flown.ReserveAfterStaging = flown.NominalReserveFraction * 0.3;
            var ticket = new WatchTicket("capture", flown, flown.DesignName + " B" + flown.Block + " · Flight " + flown.Number, "a full load",
                c.Resolve<Spatium.Company.Definitions.ScenarioDefinition>().Destination(flown.DestinationId).Name, "capture-short", aftermath: c.Resolve<Spatium.Company.Reading.IFlightAftermathReader>().After(flown.Number));
            bool shown = c.Resolve<IWatchDesk>().Show(ticket);
            Debug.Log($"PlayCapture: a draw that falls short by {ShortBy:F0} m/s put on the pad: {(shown ? "shown" : "REFUSED")}.");
        }

        static void ShowPartFailure()
        {
            IObjectResolver c = Company();
            FlightRecord flown = c.Resolve<ICompanyStateCopier>().CopyOf(State().Flights)[0];
            DesignProof proof = State().Proofs.First(p => p.DestinationId == flown.DestinationId && p.Status == ProofStatus.Proven && p.DesignId == flown.DesignId);
            flown.PayloadKg = proof.DesignPayloadKg;
            flown.NominalSpeedToSpareMs = proof.ReserveMs;
            flown.NominalReserveFraction = proof.ReserveFraction;
            flown.ReserveAfterLiftoff = proof.ReserveFraction;
            flown.ReserveAfterStaging = proof.ReserveFraction;
            flown.ActualSpeedToSpareMs = proof.ReserveMs;
            flown.ActualReserveFraction = proof.ReserveFraction;
            flown.Number = State().Flights.Count + 2;
            flown.Succeeded = false;
            flown.FailureKind = FlightFailureKind.Routine;
            flown.FailureBeat = FlightBeat.MaxQ;
            flown.FailurePart = "first-stage engine";
            flown.FailureCause = "a turbopump bearing wore through and the engines shut down at max-q";
            flown.CostM = 42.7;
            var ticket = new WatchTicket("capture", flown, flown.DesignName + " B" + flown.Block + " · Flight " + flown.Number, "a full load",
                c.Resolve<Spatium.Company.Definitions.ScenarioDefinition>().Destination(flown.DestinationId).Name, "capture-failure", aftermath: c.Resolve<Spatium.Company.Reading.IFlightAftermathReader>().After(flown.Number));
            Debug.Log($"PlayCapture: a draw that loses the engines at max-q put on the pad: {(c.Resolve<IWatchDesk>().Show(ticket) ? "shown" : "REFUSED")}.");
        }

        static void LogPlan(IWatchDeskReader desk)
        {
            WatchPlan plan = desk.Plan;
            FlightRecord record = desk.Ticket.Record;
            Debug.Log($"PlayCapture: watch plan — {desk.Ticket.Title}, payload {(record.PayloadKg / 1000).ToString("F2", CultureInfo.InvariantCulture)} t; the company says " +
                      $"{(record.Succeeded ? "delivered" : "lost: " + record.FailureKind)} with {record.ActualSpeedToSpareMs.ToString("F1", CultureInfo.InvariantCulture)} m/s to spare " +
                      $"(nominal {record.NominalSpeedToSpareMs.ToString("F1", CultureInfo.InvariantCulture)}); engines ×{plan.EngineFactor.ToString("F5", CultureInfo.InvariantCulture)} " +
                      $"after {plan.Flights} headless flights; nominal flight: {plan.Nominal}; flight of record: {plan.Record}; agrees: {plan.Agrees}; beats " +
                      string.Join(", ", Watch().Resolve<IWatchFlight>().Beats.Select(b => b.Kind + " " + b.Time.ToString("F1", CultureInfo.InvariantCulture))) + ".");
        }

        static void LogCheck(IWatchFlight flight)
        {
            WatchLiveCheck check = flight.Check;
            Debug.Log(check == null
                ? "PlayCapture: watch check — skipped (no scene flight to compare)."
                : $"PlayCapture: watch check — scene: reached orbit {check.ReachedOrbit}, {(check.ApoapsisAltitude / 1000).ToString("F2", CultureInfo.InvariantCulture)} × " +
                  $"{(check.PeriapsisAltitude / 1000).ToString("F2", CultureInfo.InvariantCulture)} km, {(check.Inclination * 180 / Math.PI).ToString("F3", CultureInfo.InvariantCulture)}°, " +
                  $"{check.Spare.ToString("F1", CultureInfo.InvariantCulture)} m/s left, T+{check.FlightTime.ToString("F1", CultureInfo.InvariantCulture)} s; same verdict {check.SameVerdict}, " +
                  $"same orbit {check.SameOrbit}.");
        }

        static void LogRegistry()
        {
            IReadOnlyList<OrbitalAssetRecord> records = Company().Resolve<IOrbitalAssetReader>().Records;
            Debug.Log($"PlayCapture: orbital registry — {records.Count} records: " + string.Join(" | ", records.Select(r => r.ToString())) +
                      $"; company assets: {string.Join(", ", State().Assets.Select(a => a.Name))}.");
        }

        /// <summary>The wall time of each rendered frame while a watched ascent plays.</summary>
        static void MeasureWatch()
        {
            if (!s_watchMeasuring || Time.frameCount == s_watchFrame)
            {
                return;
            }

            double now = Time.realtimeSinceStartupAsDouble;
            if (s_watchFrame >= 0)
            {
                s_watchFrames.Add(now - s_watchFrameAt);
            }

            s_watchFrame = Time.frameCount;
            s_watchFrameAt = now;
        }

        static void LogWatchFrames(string what)
        {
            if (s_watchFrames.Count == 0)
            {
                Debug.Log("PlayCapture: no frames were measured in the watched ascent.");
                return;
            }

            var sorted = new List<double>(s_watchFrames);
            sorted.Sort();
            string Ms(double seconds) => (seconds * 1000).ToString("F1", CultureInfo.InvariantCulture);
            Debug.Log($"PlayCapture: frames over {what}: {sorted.Count}, median {Ms(sorted[sorted.Count / 2])} ms, p99 {Ms(sorted[(int)(sorted.Count * 0.99)])} ms, " +
                      $"max {Ms(sorted[sorted.Count - 1])} ms, over 33 ms: {sorted.Count(f => f > 0.0333)} (batch-mode editor, {Screen.width}×{Screen.height} target " +
                      $"{s_target.width}×{s_target.height}, captures taken in the window are among the slow frames).");
        }

        static void CaptureWatch(string name)
        {
            Capture(name);
            IObjectResolver watch = Watch();
            if (watch == null)
            {
                return;
            }

            IWatchFlight flight = watch.Resolve<IWatchFlight>();
            IWatchReadout readout = watch.Resolve<IWatchReadout>();
            var words = new System.Text.StringBuilder();
            foreach (UnityEngine.UIElements.UIDocument document in Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None))
            {
                UnityEngine.UIElements.VisualElement root = document.rootVisualElement?.Q("watch-root");
                if (root == null)
                {
                    continue;
                }

                foreach (string label in new[] { "watch-live", "watch-rate", "watch-name", "watch-clock", "watch-altitude", "watch-speed", "watch-speed-of", "watch-reserve-value",
                             "watch-reserve-sub", "watch-spare", "watch-director", "watch-shot", "watch-dawn-status", "watch-dawn-count", "watch-result-headline",
                             "watch-result-detail", "watch-result-money" })
                {
                    string text = root.Q<UnityEngine.UIElements.Label>(label)?.text;
                    if (!string.IsNullOrEmpty(text))
                    {
                        words.Append(" | ").Append(text);
                    }
                }

                root.Q("watch-result-rows")?.Query<UnityEngine.UIElements.Label>().ForEach(l => words.Append(" || ").Append(l.text));
            }

            Debug.Log($"PlayCapture: watch {name} — phase {flight.Phase}, T {flight.MissionTime.ToString("F1", CultureInfo.InvariantCulture)} s, rate ×{flight.Rate.ToString("0.#", CultureInfo.InvariantCulture)}, " +
                      $"beats passed {flight.BeatsPassed}, reserve {(readout.Reserve * 100).ToString("F2", CultureInfo.InvariantCulture)} % ({readout.Tone}, live {readout.ReserveIsLive}), " +
                      $"camera {watch.Resolve<IDirectorCameraCommands>().Shot}{words}");
        }
    }
}

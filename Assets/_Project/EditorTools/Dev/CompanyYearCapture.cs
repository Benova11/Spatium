using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Cysharp.Threading.Tasks;
using Spatium.Company.Commands;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Core.OrbitalAssets;
using Spatium.Gameplay.Company;
using Spatium.Gameplay.Company.Board;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Proving;
using Spatium.Gameplay.Company.Session;
using Spatium.Gameplay.Company.Watch;
using Spatium.Gameplay.Flow;
using Spatium.UI.Company;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// <see cref="PlayCapture"/>'s year scenario (<c>company_year</c>, S8 T4): a new company's Board with what its opening flight left
    /// on the map, an asset selected, Jobs and the Manifest, a job taken and one declined, time shown running to a stop, the news
    /// wire — and then the whole year played by this driver as a player would (answer, sign what fits, give each first flight its go,
    /// Enter) until the Record opens on its own, its year-two answer, and a new year one. Scripted through the screens' own commands
    /// (<see cref="IBoardCommands"/>, <see cref="IJobsCommands"/>, <see cref="IRecordCommands"/>): Enter here is the real one, with
    /// time shown running. Logs the frames while time runs and what the map's read model costs.
    /// </summary>
    static partial class CompanyCapture
    {
        public const string YearScenario = "company_year";

        /// <summary>Presses of Enter the year may take before the driver gives up.</summary>
        const int MostPresses = 300;

        static readonly List<double> s_runFrames = new List<double>();
        static readonly HashSet<string> s_shotsTaken = new HashSet<string>(), s_goTried = new HashSet<string>();
        static string s_shot;
        static int s_shotSettle, s_presses, s_runFrame = -1;
        static double s_runFrameAt;

        static List<Step> BuildYear()
        {
            var steps = new List<Step>();
            void Then(Action action, int settle, Func<bool> ready) => steps.Add(new Step { Do = action, Settle = settle, Ready = ready });
            void Shot(string name, Func<bool> ready, int settle = 20) => Then(() => Capture(name), settle, ready);
            bool OnScreen(CompanyScreen screen) => Company() != null && Company().Resolve<ICompanyScreenReader>().Ready && Company().Resolve<ICompanyScreenReader>().Screen == screen;
            bool Settled() => OnScreen(CompanyScreen.Board) && Watch() == null && Company().Resolve<IProofQueue>().Pending(State()).Count == 0
                              && !Company().Resolve<IProofActivityReader>().Current.Running;
            ITimeRunReader Time() => Company().Resolve<ITimeRunReader>();
            IBoardCommands Board() => Company().Resolve<IBoardCommands>();
            IJobsCommands Jobs() => Company().Resolve<IJobsCommands>();
            INoteCommands Note() => Company().Resolve<INoteCommands>();
            bool OnThePad() => Company() != null && Watch() != null && Watch().Resolve<Spatium.Gameplay.Session.ISessionGate>().IsOpen;

            Then(() => Entry().Resolve<IGameFlowService>().EnterCompanyAsync(CompanyRequest.New(Seed), System.Threading.CancellationToken.None).Forget(), 2,
                () => Entry() != null);
            // S8 T7: F8 over the pad while the flight is checked in the simulation — the note's line shows over Watch too, and the pad's
            // keys wait while it is typed in. Enter saves it to the playtest log.
            Then(() =>
            {
                Note().Open();
                Note().Type("the wait on the pad — what am I waiting for?");
            }, 2, () => OnThePad() && (Company().Resolve<IProofActivityReader>().Current.Flights >= 2 || Company().Resolve<IWatchDeskReader>().Stage != WatchStage.AwaitingProof));
            Shot("00_pad_the_note_line_while_the_flight_is_checked", OnThePad, 40);
            Then(() =>
            {
                bool captured = Company().Resolve<Spatium.Services.Input.IKeyboardCapture>().Captured;
                Note().Enter("the wait on the pad — what am I waiting for?");
                Debug.Log($"PlayCapture: a note typed over the pad (the keyboard was the line's: {captured}) and saved; log at {Company().Resolve<Spatium.Services.Playtest.IPlaytestLogLocation>().Location}.");
            }, 4, OnThePad);
            // The opening flight is skipped to its result (company_watch watches it); what it left in orbit is filed once its proof is in.
            Then(() => { }, 2, SkipOpening);
            Then(() =>
            {
                LogBoard("the opening flight is on the map");
                LogRegistry();
                LogMapCost();
            }, 10, () => Settled() && Company().Resolve<IOrbitalAssetReader>().Records.Count >= 2);
            Shot("01_board_the_map_after_the_opening_flight", Settled, 30);

            Then(() => Board().Select(Company().Resolve<IBoardMapReader>().Read(Today()).Assets.First(a => a.Kind == MapAssetKind.Satellite).Key), 2, Settled);
            Shot("02_board_a_satellite_selected", Settled);
            Then(() => Board().Select(Company().Resolve<IBoardMapReader>().Read(Today()).Assets.First(a => a.Kind == MapAssetKind.UpperStage).Key), 2, Settled);
            Shot("03_board_its_upper_stage_selected", Settled);
            Then(() => Board().Select(string.Empty), 2, Settled);

            Then(() => Company().Resolve<ICompanyFlow>().Go(CompanyScreen.Jobs), 2, Settled);
            Shot("04_jobs_and_the_manifest", () => OnScreen(CompanyScreen.Jobs));
            Then(() =>
            {
                JobView job = Company().Resolve<IJobsBoardReader>().Jobs().First(j => j.Status == JobStatus.Open && !j.IsPrize && j.Fit.State == FitState.Fits);
                Jobs().Sign(job.Id);
                Debug.Log($"PlayCapture: took {job.Title} ({BoardText.Fit(Format(), job.Fit)}).");
            }, 2, () => OnScreen(CompanyScreen.Jobs));
            Shot("05_jobs_a_job_taken", () => OnScreen(CompanyScreen.Jobs));
            Then(() =>
            {
                // The one the rocket as built cannot reach is passed over: a decision, in the log.
                IReadOnlyList<JobView> jobs = Company().Resolve<IJobsBoardReader>().Jobs();
                JobView job = jobs.FirstOrDefault(j => j.Status == JobStatus.Open && !j.IsPrize && j.Fit.State == FitState.CannotReach)
                              ?? jobs.First(j => j.Status == JobStatus.Open && !j.IsPrize);
                int decisions = State().Decisions.Count;
                Jobs().Decline(job.Id);
                DecisionRecord last = State().Decisions[State().Decisions.Count - 1];
                Debug.Log($"PlayCapture: declined {job.Title} — decisions {decisions} → {State().Decisions.Count} (the last: {last.Kind}, \"{last.Text}\"), " +
                          $"the job is {State().Jobs.First(j => j.JobId == job.Id).Status} and declined: {State().Jobs.First(j => j.JobId == job.Id).Declined}; " +
                          $"the command log holds {Company().Resolve<ICompanySession>().History.Count(c => c is DeclineJob)} decline.");
            }, 2, () => OnScreen(CompanyScreen.Jobs));
            Shot("06_jobs_one_declined", () => OnScreen(CompanyScreen.Jobs));
            Then(() => Company().Resolve<ICompanyFlow>().Go(CompanyScreen.Board), 2, () => OnScreen(CompanyScreen.Jobs));
            Shot("07_board_before_time_runs", Settled);
            Then(() =>
            {
                Note().Open();
                Note().Type("took the easy job without thinking");
            }, 2, Settled);
            Shot("07b_board_the_note_line", Settled, 30);
            Then(() => Note().Enter("took the easy job without thinking"), 4, Settled);

            // Enter: time is shown running — caught on the way, then at the stop it comes to.
            Then(() =>
            {
                Board().Run();
                LogBoard("Enter");
            }, 2, Settled);
            Shot("08_board_time_running", () => OnScreen(CompanyScreen.Board) && Time().Running && Time().ShownDay - Time().FromDay >= 9, 0);
            Shot("09_board_the_stop_it_came_to", () => OnScreen(CompanyScreen.Board) && !Time().Running);
            Then(() => Board().ToggleNews(), 2, () => OnScreen(CompanyScreen.Board) && !Time().Running);
            Shot("10_board_the_news_wire_open", () => OnScreen(CompanyScreen.Board));
            Then(() => Board().ToggleNews(), 2, () => OnScreen(CompanyScreen.Board));

            // The whole year, as a player would play it, to the Record.
            Then(() =>
            {
                LogRunFrames();
                LogYear();
            }, 30, PlayTheYear);
            Shot("20_record_the_years_end", () => OnScreen(CompanyScreen.Record), 30);
            Then(() => Company().Resolve<IRecordCommands>().ContinueIntoYearTwo(), 2, () => OnScreen(CompanyScreen.Record));
            Shot("21_record_year_two_is_not_in_the_prototype", () => OnScreen(CompanyScreen.Record));
            Then(() => Company().Resolve<ICompanyFlow>().Go(CompanyScreen.Board), 2, () => OnScreen(CompanyScreen.Record));
            Shot("22_board_at_the_years_end", () => OnScreen(CompanyScreen.Board), 30);
            Then(() => Company().Resolve<ICompanyFlow>().Go(CompanyScreen.Record), 2, () => OnScreen(CompanyScreen.Board));
            Then(() =>
            {
                Debug.Log("PlayCapture: start a new year one.");
                Company().Resolve<IRecordCommands>().StartANewYear();
            }, 10, () => OnScreen(CompanyScreen.Record));
            Shot("23_a_new_year_one_on_the_pad", () => Company() != null && State() != null && State().Seed != Seed && Watch() != null
                                                       && Watch().Resolve<Spatium.Gameplay.Session.ISessionGate>().IsOpen, 90);
            Then(() => Debug.Log($"PlayCapture: a new company on seed {State().Seed}: month {State().Month}, cash {Format().Money(State().CashM)}, {State().Flights.Count} flight booked."),
                2, () => Company() != null);
            return steps;
        }

        static int Today() => Company().Resolve<ICompanyOverviewReader>().Company().Today;

        /// <summary>
        /// One editor update of the driver playing the year: it waits while time runs, a proof flies or a capture settles, and otherwise
        /// does the one next thing a player would — answer a question, take a job that fits, give a first flight its go — or presses
        /// Enter. True once the Record is up.
        /// </summary>
        static bool PlayTheYear()
        {
            IObjectResolver c = Company();
            if (c == null || !c.Resolve<ICompanyScreenReader>().Ready)
            {
                return false;
            }

            if (s_shot != null)
            {
                if (--s_shotSettle <= 0)
                {
                    Capture(s_shot);
                    s_shot = null;
                }

                return false;
            }

            CompanyScreen screen = c.Resolve<ICompanyScreenReader>().Screen;
            if (screen == CompanyScreen.Record)
            {
                return true;
            }

            if (screen == CompanyScreen.Jobs)
            {
                c.Resolve<ICompanyFlow>().Go(CompanyScreen.Board);
                return false;
            }

            // A first flight on the pad is skipped to its result: the go is booked by the desk (company_watch watches one).
            if (c.Resolve<IWatchDeskReader>().Stage != WatchStage.None)
            {
                c.Resolve<IWatchDesk>().Conclude(Spatium.Gameplay.Company.Watch.WatchLeave.Unseen);
                return false;
            }

            // A flight skipped to its result has its orbital records filed off-screen, a few seconds later: the map is looked at with them.
            if (screen != CompanyScreen.Board || Watch() != null || c.Resolve<ITimeRunReader>().Running || c.Resolve<IProofQueue>().Pending(State()).Count > 0
                || c.Resolve<IProofActivityReader>().Current.Running || State().Flights.Any(f => f.First && f.Succeeded && !f.Filed))
            {
                return false;
            }

            if (s_presses > MostPresses)
            {
                throw new InvalidOperationException("PlayCapture: the year did not end.");
            }

            IReadOnlyList<QuestionView> questions = c.Resolve<IEventsReader>().Questions();
            if (questions.Count > 0)
            {
                if (TakeShot("11_board_a_question_for_you"))
                {
                    return false;
                }

                bool answered = c.Resolve<ICompanyCommands>().Do(new AnswerQuestion(questions[0].Id, questions[0].Options[0])).Accepted;
                Debug.Log($"PlayCapture: answered {questions[0].Kind} with {questions[0].Options[0]} ({(answered ? "accepted" : "refused")}).");
                return false;
            }

            foreach (JobView job in c.Resolve<IJobsBoardReader>().Jobs())
            {
                if (job.Status == JobStatus.Open && !job.Declined && !job.IsPrize && (job.Fit.State == FitState.Fits || job.Fit.State == FitState.Marginal))
                {
                    c.Resolve<IJobsCommands>().Sign(job.Id);
                    JobView signed = c.Resolve<IJobsBoardReader>().Jobs().First(j => j.Id == job.Id);
                    Debug.Log($"PlayCapture: day {Today()}: took {job.Title} ({BoardText.Fit(Format(), job.Fit)})" +
                              (signed.FliesLate ? $" — onto a late slot: {JobsText.Late(Format(), signed.FlightDay, signed.FliesAfterTheYear, signed.DeadlineDay)}." : "."));
                    return false;
                }
            }

            foreach (ManifestRowView row in c.Resolve<IManifestReader>().Rows())
            {
                if (row.FirstFlight && row.CanFlyNow && s_goTried.Add(row.EntryId + "@" + Today()))
                {
                    if (TakeShot("12_board_a_first_flight_waits_for_its_go"))
                    {
                        s_goTried.Remove(row.EntryId + "@" + Today());
                        return false;
                    }

                    int flights = State().Flights.Count;
                    c.Resolve<IJobsCommands>().Go(row.EntryId);
                    if (c.Resolve<IWatchDeskReader>().Stage != WatchStage.None)
                    {
                        c.Resolve<IWatchDesk>().Conclude(Spatium.Gameplay.Company.Watch.WatchLeave.Unseen);
                    }

                    FlightRecord flown = State().Flights.Count > flights ? State().Flights[State().Flights.Count - 1] : null;
                    Debug.Log($"PlayCapture: day {Today()}: go for launch {row.DesignName} B{row.Block} to {row.DestinationId} — " +
                              (flown == null ? "refused" : flown.Succeeded ? "delivered" : "lost: " + flown.FailureCause) + ".");
                    return false;
                }
            }

            // S8 T7 (gate-4 C-B1): a signed job on a slot after its deadline — amber on the Manifest and its card, and the stop that says so.
            StopHalt halt = c.Resolve<IYearRunReader>().Current;
            if (halt.Waits && halt.Events.Any(e => e.Type == CompanyEventType.DeadlineSoon && e.Text.Contains("is planned")) && TakeShot("17_board_the_late_slot_stop"))
            {
                Debug.Log("PlayCapture: day " + Today() + ": a late-slot stop: " + string.Join(" | ", halt.Events.Where(e => e.Type == CompanyEventType.DeadlineSoon).Select(e => e.Text)));
                return false;
            }

            ManifestRowView late = c.Resolve<IManifestReader>().Rows().FirstOrDefault(r => r.Late);
            if (late != null && !s_shotsTaken.Contains("16_jobs_a_late_slot_amber"))
            {
                Debug.Log($"PlayCapture: day {Today()}: a late slot on the Manifest: {JobsText.LateRow(Format(), late, late.LateJobId)}.");
                c.Resolve<ICompanyFlow>().Go(CompanyScreen.Jobs);
                TakeShot("16_jobs_a_late_slot_amber");
                return false;
            }

            // Along the way: the notifications after a run, and the Board at mid-year.
            int notices = c.Resolve<IEventsReader>().Notices(c.Resolve<ITimeRunReader>().EventsBefore, 2).Count;
            if ((notices > 0 && s_presses > 1 && TakeShot("13_board_notifications_after_a_run")) || (State().Month >= 6 && TakeShot("14_board_mid_year")))
            {
                return false;
            }

            if (State().Month >= 6 && !s_shotsTaken.Contains("15_jobs_mid_year"))
            {
                // The Jobs screen at mid-year, then back.
                c.Resolve<ICompanyFlow>().Go(CompanyScreen.Jobs);
                TakeShot("15_jobs_mid_year");
                return false;
            }

            s_presses++;
            c.Resolve<IBoardCommands>().Run();
            LogBoard("Enter " + s_presses);
            return false;
        }

        /// <summary>Asks for a capture once: true when it was just queued (the driver waits for it to settle), false when it has been taken before.</summary>
        static bool TakeShot(string name)
        {
            if (!s_shotsTaken.Add(name))
            {
                return false;
            }

            s_shot = name;
            s_shotSettle = 24;
            return true;
        }

        // ------------------------------------------------------------------ what it cost

        /// <summary>The wall time of each rendered frame while time is shown running.</summary>
        static void MeasureRun()
        {
            IObjectResolver c = s_scenario == YearScenario ? Company() : null;
            if (c == null || !c.Resolve<ICompanyScreenReader>().Ready || !c.Resolve<ITimeRunReader>().Running)
            {
                s_runFrame = -1;
                return;
            }

            if (Time.frameCount == s_runFrame)
            {
                return;
            }

            double now = Time.realtimeSinceStartupAsDouble;
            if (s_runFrame >= 0 && s_runFrame != s_captureFrame)
            {
                // (A capture's own read-back is not a frame of the run.)
                s_runFrames.Add(now - s_runFrameAt);
            }

            s_runFrame = Time.frameCount;
            s_runFrameAt = now;
        }

        static void LogRunFrames()
        {
            if (s_runFrames.Count == 0)
            {
                Debug.Log("PlayCapture: no frames were measured while time ran.");
                return;
            }

            var sorted = new List<double>(s_runFrames);
            sorted.Sort();
            string Of(double seconds) => (seconds * 1000).ToString("F1", CultureInfo.InvariantCulture);
            Debug.Log($"PlayCapture: frames while time ran: {sorted.Count}, median {Of(sorted[sorted.Count / 2])} ms, p99 {Of(sorted[(int)(sorted.Count * 0.99)])} ms, " +
                      $"max {Of(sorted[sorted.Count - 1])} ms, over 33 ms: {sorted.Count(f => f > 0.0333)} (batch-mode editor; a month's end and the Board's refresh after it " +
                      "fall in these frames).");
        }

        /// <summary>What the map's read model costs on the main thread: with every orbit drawn again (a new day), and with positions only.</summary>
        static void LogMapCost()
        {
            IBoardMapReader map = Company().Resolve<IBoardMapReader>();
            int today = Today();
            double redrawn = Milliseconds(() => map.Read(today + 1)), again = Milliseconds(() => map.Read(today + 1));
            map.Read(today);
            BoardMapView view = map.Read(today);
            Debug.Log($"PlayCapture: the map's read model: {view.Assets.Count} assets, {Ms(redrawn)} with every orbit drawn again (a new day), {Ms(again)} with positions only; " +
                      "read when the company or the day moves, the element painted then — nothing per frame.");
            foreach (MapAsset asset in view.Assets)
            {
                Debug.Log($"PlayCapture: map asset {asset.Key}: {BoardText.AssetName(Format(), asset)} — {Format().Orbit(asset.PeriapsisAltitude, asset.ApoapsisAltitude, asset.Inclination)}, " +
                          $"at ({asset.X.ToString("F3", CultureInfo.InvariantCulture)}, {asset.Y.ToString("F3", CultureInfo.InvariantCulture)}, {asset.Z.ToString("F3", CultureInfo.InvariantCulture)}) Earth radii.");
            }
        }

        static void LogYear()
        {
            IObjectResolver c = Company();
            YearSummary summary = c.Resolve<IRecordReader>().Summary();
            Debug.Log($"PlayCapture: the year is played — outcome {summary.Outcome}, {s_presses} presses of Enter, cash {Format().Money(summary.StartCashM)} → {Format().Money(summary.CashM)}, " +
                      $"{summary.Flights} flights, {summary.Lost} lost, jobs delivered: {string.Join(", ", summary.JobsWon)}; to the rival: {string.Join(", ", summary.JobsToRival)}; " +
                      $"decisions {State().Decisions.Count}, stops {State().Events.Where(e => e.StopsByDefault).Select(e => e.DayOfYear).Distinct().Count()}, " +
                      $"orbital records {c.Resolve<IOrbitalAssetReader>().Records.Count}.");
        }
    }
}

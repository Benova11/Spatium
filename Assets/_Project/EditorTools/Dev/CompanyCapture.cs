using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Cysharp.Threading.Tasks;
using Spatium.App;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Gameplay.Company;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Proving;
using Spatium.Gameplay.Company.Session;
using Spatium.Gameplay.Flow;
using Spatium.UI.Company;
using Spatium.UI.Entry;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using Object = UnityEngine.Object;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// <see cref="PlayCapture"/>'s company scenario (<c>company_board</c>, S8 T3): the title screen, New company, the Board while the
    /// starting rocket is proven by flying (with the frame times measured while the proofs fly and as each is accepted on the main
    /// thread), the Board proven, Enter to the first stops, a job signed, a first flight given its go, then out to the title screen and
    /// back in through Continue — the loaded year's hash against the one that was left. Scripted through the screens' own commands
    /// (<see cref="IJobsCommands"/>; Enter here is the model's run in one go) and the game flow; every capture logs the Board's words.
    /// The driver's other scenarios are its other files: the design desk (<c>company_desk</c>, <c>CompanyDeskCapture.cs</c>), a watched
    /// flight (<c>company_watch</c>, <c>CompanyWatchCapture.cs</c>) and a whole year from the Board to the Record with time shown
    /// running (<c>company_year</c>, <c>CompanyYearCapture.cs</c>).
    /// </summary>
    static partial class CompanyCapture
    {
        public const string Scenario = "company_board";

        /// <summary>The scenario being driven (<see cref="Scenario"/> or <see cref="DeskScenario"/>).</summary>
        static string s_scenario = Scenario;

        /// <summary>The scripted year's seed (a capture is the same year every run).</summary>
        const string Seed = "capture-year-one";

        sealed class Step
        {
            public Func<bool> Ready;
            public Action Do;
            public int Settle;
        }

        static List<Step> s_steps;
        static int s_next, s_settled;
        static string s_outDir;
        static RenderTexture s_target, s_uiTarget;
        static PanelSettings s_panel;
        static bool s_panelClearColor;
        static Color s_panelClearValue;
        static Camera s_bound;
        static double s_waitStarted;

        // Frame times while the proofs fly (wall clock between rendered frames).
        static bool s_measuring;
        static int s_lastFrame = -1, s_lastRevision;
        static double s_lastFrameAt, s_provingStarted;
        static readonly List<double> s_frames = new List<double>(), s_acceptFrames = new List<double>();
        static ulong s_leftHash;
        static double s_longest, s_longestAt;

        public static bool Handles(string scenario) => scenario == Scenario || scenario == DeskScenario || scenario == WatchScenario || scenario == YearScenario;

        /// <summary>Runs one editor update; false while it is still running, true when done.</summary>
        public static bool Drive(string scenario, int width, int height)
        {
            if (s_steps == null)
            {
                Time.captureFramerate = 60;
                s_scenario = scenario;
                s_outDir = Path.Combine(Directory.GetCurrentDirectory(), "Library/captures", scenario);
                Directory.CreateDirectory(s_outDir);
                s_target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                s_uiTarget = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                s_steps = scenario == DeskScenario ? BuildDesk() : scenario == WatchScenario ? BuildWatch() : scenario == YearScenario ? BuildYear() : Build();
                s_waitStarted = Time.realtimeSinceStartupAsDouble;
                Debug.Log($"PlayCapture: company scenario started, {s_steps.Count} steps.");
            }

            Rebind();
            Measure();
            MeasureWatch();
            MeasureRun();
            LogReadings();
            if (s_next >= s_steps.Count)
            {
                return true;
            }

            Step step = s_steps[s_next];
            if (!step.Ready())
            {
                if (Time.realtimeSinceStartupAsDouble - s_waitStarted > 420.0)
                {
                    throw new TimeoutException($"PlayCapture: step {s_next} of the company scenario never became ready.");
                }

                return false;
            }

            if (s_settled++ < step.Settle)
            {
                return false;
            }

            step.Do();
            s_next++;
            s_settled = 0;
            s_waitStarted = Time.realtimeSinceStartupAsDouble;
            return false;
        }

        static List<Step> Build()
        {
            var steps = new List<Step>();
            void Then(Action action, int settle, Func<bool> ready) => steps.Add(new Step { Do = action, Settle = settle, Ready = ready });
            void Shot(string name, Func<bool> ready, int settle = 20) => Then(() => Capture(name), settle, ready);
            bool OnBoard() => Company() != null && Company().Resolve<ICompanyScreenReader>().Ready;
            bool Proven() => OnBoard() && Company().Resolve<IProofQueue>().Pending(State()).Count == 0 && !Company().Resolve<IProofActivityReader>().Current.Running;

            Shot("00_title_new_company", () => Entry() != null);
            Then(() => Entry().Resolve<IGameFlowService>().EnterCompanyAsync(CompanyRequest.New(Seed), System.Threading.CancellationToken.None).Forget(), 2,
                () => Entry() != null);
            // A new company opens on the pad at dawn (S8 T6): this scenario's subject is the Board — the opening flight is skipped (company_watch plays it).
            Then(() => { }, 2, SkipOpening);
            Then(() =>
            {
                s_measuring = true;
                s_provingStarted = Time.realtimeSinceStartupAsDouble;
                s_lastRevision = Company().Resolve<ICompanyRevision>().Revision;
            }, 0, OnBoard);
            Shot("01_board_new_company_being_proven", () => OnBoard() && Company().Resolve<IProofActivityReader>().Current.Flights >= 3, 4);
            // Every job the rocket can fly is signed while the proofs fly: the polar one is a first flight, which waits for its proof.
            Then(() => SignWhatFits(), 2, OnBoard);
            Shot("02_board_first_flight_being_proven", () => OnBoard() && Company().Resolve<IProofActivityReader>().Current.DestinationId == "polar"
                                                             && Company().Resolve<IProofActivityReader>().Current.Flights >= 3, 4);
            Then(() =>
            {
                s_measuring = false;
                LogFrames();
                LogProofs();
            }, 2, Proven);
            Shot("03_board_proven_first_flight_waits_for_its_go", Proven);

            // The go: skipped to its result here (company_watch watches one), the result the model's own stop.
            Then(() => GoWhenOffered(12), 2, Proven);
            Shot("04_board_first_flight_result_as_a_stop", Proven);

            // Enter: past the halts on screen, then time to the next stops.
            Then(() =>
            {
                Press();
                RunToAStop();
            }, 2, Proven);
            Shot("05_board_a_stop_on", Proven);
            Then(() =>
            {
                Press();
                RunToAStop();
                Press();
                RunToAStop();
            }, 2, Proven);
            Shot("06_board_a_few_stops_on", Proven);

            // The design desk and back (its own scenario, company_desk, plays it through).
            Then(() => Company().Resolve<ICompanyFlow>().Go(CompanyScreen.Design), 2, Proven);
            Shot("07_design_desk", Proven, 30);
            Then(() => Company().Resolve<ICompanyFlow>().Go(CompanyScreen.Board), 2, Proven);

            // Out to the title screen (the year is saved), and back in through Continue.
            Then(() =>
            {
                s_leftHash = Company().Resolve<ICompanyStateHasher>().Hash(State());
                Debug.Log($"PlayCapture: leaving the company — state hash {s_leftHash}, events shown {Company().Resolve<IYearRunReader>().EventsShown}.");
                Company().Resolve<ICompanyExit>().ToMenu();
            }, 2, Proven);
            Shot("08_title_continue", () => Entry() != null && Entry().Resolve<EntryScreenPresenter>().CompanyContinueSlot != null, 10);
            Then(() => Entry().Resolve<IEntryCommands>().ContinueCompany(Entry().Resolve<EntryScreenPresenter>().CompanyContinueSlot), 2, () => Entry() != null);
            Then(() =>
            {
                ulong hash = Company().Resolve<ICompanyStateHasher>().Hash(State());
                Debug.Log($"PlayCapture: continued — state hash {hash} ({(hash == s_leftHash ? "the same" : "DIFFERENT")}), proofs awaited " +
                          $"{Company().Resolve<IProofQueue>().Pending(State()).Count}, stale designs {Company().Resolve<IProofQueue>().DesignsToRequest(State()).Count}.");
            }, 2, OnBoard);
            Shot("09_board_continued", OnBoard);
            return steps;
        }

        // ------------------------------------------------------------------ the Board, scripted

        static void Press()
        {
            Company().Resolve<ICompanyCommands>().Run();
            LogBoard("Enter");
        }

        /// <summary>Enter until months have ended and a halt waits (or the year is over).</summary>
        static void RunToAStop()
        {
            for (int i = 0; i < 24; i++)
            {
                int month = State().Month;
                Company().Resolve<ICompanyCommands>().Run();
                if ((State().Month != month && Company().Resolve<IYearRunReader>().Current.Waits) || State().Outcome != CompanyOutcome.Running)
                {
                    break;
                }
            }

            LogBoard("ran to a stop");
        }

        static void SignWhatFits()
        {
            foreach (JobView job in Company().Resolve<IJobsBoardReader>().Jobs())
            {
                if (job.Status == JobStatus.Open && (job.Fit.State == FitState.Fits || job.Fit.State == FitState.Marginal))
                {
                    Company().Resolve<IJobsCommands>().Sign(job.Id);
                    Debug.Log($"PlayCapture: signed {job.Title} ({BoardText.Fit(Format(), job.Fit)}).");
                }
            }

            LogBoard("jobs signed");
        }

        /// <summary>Gives the first first-flight its go as soon as the Manifest offers it, running time until it does (at most <paramref name="presses"/> presses).</summary>
        static void GoWhenOffered(int presses)
        {
            for (int i = 0; i <= presses; i++)
            {
                foreach (ManifestRowView row in Company().Resolve<IManifestReader>().Rows())
                {
                    if (row.FirstFlight && row.CanFlyNow)
                    {
                        int flights = State().Flights.Count;
                        Company().Resolve<IJobsCommands>().Go(row.EntryId);
                        // A first flight goes to the pad (S8 T6): here it is skipped to its result at once — the go is booked by the desk.
                        if (Company().Resolve<Spatium.Gameplay.Company.Watch.IWatchDeskReader>().Stage != Spatium.Gameplay.Company.Watch.WatchStage.None)
                        {
                            Company().Resolve<Spatium.Gameplay.Company.Watch.IWatchDesk>().Conclude(Spatium.Gameplay.Company.Watch.WatchLeave.Unseen);
                        }

                        FlightRecord flown = State().Flights.Count > flights ? State().Flights[State().Flights.Count - 1] : null;
                        Debug.Log($"PlayCapture: go for launch {row.DesignName} B{row.Block} to {row.DestinationId} — " +
                                  (flown == null ? "refused" : flown.Succeeded ? "delivered" : "lost") + ".");
                        LogBoard("first flight flown");
                        return;
                    }
                }

                Company().Resolve<ICompanyCommands>().Run();
            }

            LogBoard("no first flight was offered its go");
        }

        static void LogBoard(string what)
        {
            IObjectResolver c = Company();
            CompanyView company = c.Resolve<ICompanyOverviewReader>().Company();
            StopHalt halt = c.Resolve<IYearRunReader>().Current;
            var text = new StringBuilder();
            text.Append("PlayCapture: board (").Append(what).Append(") day ").Append(company.Today).Append(" month ").Append(company.Month).Append(" cash ")
                .Append(Format().Money(company.CashM)).Append(" outcome ").Append(company.Outcome).Append(" manifest ").Append(c.Resolve<IManifestReader>().Rows().Count)
                .Append(" halt ").Append(halt.Waits ? halt.Events.Count + ": " + string.Join(" | ", halt.Events.Select(e => e.Text)) : "none");
            Debug.Log(text.ToString());
        }

        static void LogProofs()
        {
            double seconds = Time.realtimeSinceStartupAsDouble - s_provingStarted;
            foreach (DesignProof proof in State().Proofs)
            {
                Debug.Log($"PlayCapture: proof {proof.DesignId} {proof.DestinationId}: {proof.Status}, {(proof.PayloadKg / 1000).ToString("F2", CultureInfo.InvariantCulture)} t " +
                          $"(estimate {(proof.EstimatePayloadKg / 1000).ToString("F2", CultureInfo.InvariantCulture)} t), {proof.Flights} flights.");
            }

            Debug.Log($"PlayCapture: starting proofs flown in {seconds.ToString("F1", CultureInfo.InvariantCulture)} s of wall time from the Board coming up.");
        }

        // ------------------------------------------------------------------ frame times

        /// <summary>The wall time of each rendered frame while the proofs fly, and of the frames in which the company's revision moved (a proof accepted on the main thread).</summary>
        static void Measure()
        {
            if (!s_measuring || Time.frameCount == s_lastFrame)
            {
                return;
            }

            double now = Time.realtimeSinceStartupAsDouble;
            if (s_lastFrame >= 0)
            {
                double frame = now - s_lastFrameAt;
                s_frames.Add(frame);
                if (frame > s_longest)
                {
                    s_longest = frame;
                    s_longestAt = now - s_provingStarted;
                }
                IObjectResolver company = Company();
                int revision = company != null ? company.Resolve<ICompanyRevision>().Revision : s_lastRevision;
                if (revision != s_lastRevision)
                {
                    s_acceptFrames.Add(frame);
                    s_lastRevision = revision;
                }
            }

            s_lastFrame = Time.frameCount;
            s_lastFrameAt = now;
        }

        static void LogFrames()
        {
            if (s_frames.Count == 0)
            {
                Debug.Log("PlayCapture: no frames were measured while the proofs flew.");
                return;
            }

            var sorted = new List<double>(s_frames);
            sorted.Sort();
            string Ms(double seconds) => (seconds * 1000).ToString("F1", CultureInfo.InvariantCulture);
            Debug.Log($"PlayCapture: frames while proving: {sorted.Count}, median {Ms(sorted[sorted.Count / 2])} ms, p99 {Ms(sorted[(int)(sorted.Count * 0.99)])} ms, " +
                      $"max {Ms(sorted[sorted.Count - 1])} ms ({s_longestAt.ToString("F1", CultureInfo.InvariantCulture)} s in), over 33 ms: {sorted.Count(f => f > 0.0333)}; frames in which a proof was accepted on the main thread: " +
                      (s_acceptFrames.Count == 0 ? "none seen" : string.Join(", ", s_acceptFrames.Select(Ms)) + " ms") + " (batch-mode editor, every core but one flying).");
        }

        // ------------------------------------------------------------------ scopes, targets, capture

        static IObjectResolver Entry()
        {
            EntryLifetimeScope entry = Object.FindAnyObjectByType<EntryLifetimeScope>();
            return entry != null && entry.Container != null ? entry.Container : null;
        }

        static IObjectResolver Company()
        {
            CompanyLifetimeScope company = Object.FindAnyObjectByType<CompanyLifetimeScope>();
            return company != null && company.Container != null ? company.Container : null;
        }

        static CompanyState State() => Company().Resolve<ICompanyStateSource>().Current;

        static Spatium.UI.Formatting.ICompanyFormatter Format() => Company().Resolve<Spatium.UI.Formatting.ICompanyFormatter>();

        static void Rebind()
        {
            Camera camera = Camera.main;
            if (camera == null || camera == s_bound)
            {
                return;
            }

            s_bound = camera;
            camera.targetTexture = s_target;
            if (s_panel != null)
            {
                return;
            }

            s_panel = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>(Spatium.EditorTools.Content.UiContentBuilder.PanelSettingsPath)
                      ?? throw new InvalidOperationException("PlayCapture: no HUD panel settings.");
            s_panelClearColor = s_panel.clearColor;
            s_panelClearValue = s_panel.colorClearValue;
            s_panel.targetTexture = s_uiTarget;
            s_panel.clearColor = true;
            s_panel.colorClearValue = Color.clear;
        }

        /// <summary>Leaves the panel asset as the scene builder wrote it.</summary>
        public static void RestorePanel()
        {
            if (s_panel != null)
            {
                s_panel.targetTexture = null;
                s_panel.clearColor = s_panelClearColor;
                s_panel.colorClearValue = s_panelClearValue;
                s_panel = null;
            }
        }

        /// <summary>The frame the last capture was read back in.</summary>
        static int s_captureFrame = -1;

        static void Capture(string name)
        {
            s_captureFrame = Time.frameCount;
            Color32[] pixels = PlayCapture.Read(s_target);
            PlayCapture.Composite(pixels, PlayCapture.Read(s_uiTarget));
            var texture = new Texture2D(s_target.width, s_target.height, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(Path.Combine(s_outDir, name + ".png"), texture.EncodeToPNG());
            Object.Destroy(texture);
            var words = new StringBuilder();
            foreach (UIDocument document in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                Label proof = document.rootVisualElement?.Q<Label>("board-proof");
                Label date = document.rootVisualElement?.Q<Label>("board-date");
                Label cash = document.rootVisualElement?.Q<Label>("board-cash");
                if (date != null)
                {
                    words.Append(date.text).Append(" · ").Append(cash?.text).Append(" · ").Append(string.IsNullOrEmpty(proof?.text) ? "no proof under way" : proof.text);
                    document.rootVisualElement.Q("board-flights-list")?.Query<Label>().ForEach(l => words.Append(" || ").Append(l.text));
                    DeskWords(document.rootVisualElement.Q("desk-root"), words);
                }
            }

            Debug.Log($"PlayCapture: captured {name} — {(words.Length > 0 ? words.ToString() : "title screen")}");
        }
    }
}

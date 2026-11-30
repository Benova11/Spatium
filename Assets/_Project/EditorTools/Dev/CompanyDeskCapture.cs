using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Cysharp.Threading.Tasks;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.State;
using Spatium.Gameplay.Company;
using Spatium.Gameplay.Company.Desk;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Session;
using Spatium.Gameplay.Flow;
using Spatium.UI.Company;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The design desk's scenario (<c>company_desk</c>, S8 T5), <see cref="CompanyCapture"/>'s other half: a new company, the Board's
    /// actions timed on the main thread (signing a job and the refresh after it — the T3 log's unexplained long frames), then the desk
    /// on Block 1, a stretched draft with its estimate and each change's cost measured (the frame's share and the desk thread's), Prove
    /// with its rehearsals listed, the proof report, a draft the parts cannot build, a weak upper stage proven while the Board is up, a
    /// proof stopped, a proposal on the sheet, and the stretched block built. Scripted through the desk's own commands
    /// (<see cref="IDesignDeskCommands"/>); every capture logs the desk's words.
    /// </summary>
    static partial class CompanyCapture
    {
        public const string DeskScenario = "company_desk";

        static readonly List<string> s_changes = new List<string>();

        static List<Step> BuildDesk()
        {
            var steps = new List<Step>();
            void Then(Action action, int settle, Func<bool> ready) => steps.Add(new Step { Do = action, Settle = settle, Ready = ready });
            void Shot(string name, Func<bool> ready, int settle = 12) => Then(() => Capture(name), settle, ready);
            bool OnBoard() => Company() != null && Company().Resolve<ICompanyScreenReader>().Ready;
            bool Quiet() => OnBoard() && Company().Resolve<IProofQueue>().Pending(State()).Count == 0 && !Company().Resolve<IProofActivityReader>().Current.Running;
            IDesignDesk Desk() => Company().Resolve<IDesignDesk>();
            IDesignDeskCommands Do() => Company().Resolve<IDesignDeskCommands>();
            bool Read() => OnBoard() && Desk().ReadingIsCurrent && Desk().Options != null;
            bool ReadWithProposals() => Read() && Desk().Proposals != null;
            bool Landed(int rehearsals) => Desk().Proving.Legs.Count > 0 && Desk().Proving.Legs[Desk().Proving.Legs.Count - 1].Rehearsals.Count >= rehearsals;

            Then(() => Entry().Resolve<IGameFlowService>().EnterCompanyAsync(CompanyRequest.New(Seed), System.Threading.CancellationToken.None).Forget(), 2,
                () => Entry() != null);
            // A new company opens on the pad at dawn (S8 T6): this scenario's subject is the Board — the opening flight is skipped (company_watch plays it).
            Then(() => { }, 2, SkipOpening);

            // The Board's long frames (T3's log): what signing a job and the refresh after it cost on the main thread, first time and again.
            Then(() =>
            {
                s_measuring = true;
                s_provingStarted = Time.realtimeSinceStartupAsDouble;
                s_lastRevision = Company().Resolve<ICompanyRevision>().Revision;
                TimeBoard("with nothing signed");
                SignTimed();
                TimeBoard("after signing");
                TimeBoard("again (everything asked before)");
            }, 4, OnBoard);
            Then(() =>
            {
                s_measuring = false;
                LogFrames();
                LogProofs();
            }, 2, Quiet);

            // The desk on Block 1, proven.
            Then(() => Company().Resolve<ICompanyFlow>().Go(CompanyScreen.Design), 2, Quiet);
            Shot("01_desk_block_1", ReadWithProposals);

            // A stretched draft: the booster's tank one step longer. Then each kind of change, measured.
            Then(() => Change("booster tank +1 (first time)", () => Do().StepTank(0, 1)), 2, ReadWithProposals);
            Shot("02_desk_stretched_draft_estimate", Read);
            Then(() => Change("booster tank +1 more", () => Do().StepTank(0, 1)), 2, Read);
            Then(() => Change("booster engines −1", () => Do().StepEngines(0, -1)), 2, Read);
            Then(() => Change("upper tank +1", () => Do().StepTank(1, 1)), 2, Read);
            Then(() => Change("upper engine: Vela", () => Do().ChooseEngine(1, "vela")), 2, Read);
            Then(() => Change("booster tank −1 (seen before)", () => Do().StepTank(0, -1)), 2, Read);
            Then(() => Change("discard (the block as built: seen before)", () => Do().Discard()), 2, Read);
            Then(() => Change("booster tank +1 (seen before)", () => Do().StepTank(0, 1)), 2, Read);
            Then(LogChanges, 2, Read);

            // Prove: the rehearsals as they land, then the report.
            Then(() => Do().Prove(), 2, Read);
            Shot("03_desk_proving_rehearsals_listed", () => Landed(8), 4);
            Then(() => LogDesk("proven"), 2, () => Desk().Proving.Status == DeskProofStatus.Done && Read());
            Shot("04_desk_proof_report", Read);

            // A draft the parts cannot build: seven engines on a thrust structure that takes eight or nine.
            Then(() =>
            {
                Do().Discard();
                Do().StepEngines(0, -2);
            }, 2, Read);
            Shot("05_desk_unbuildable_draft", Read);

            // A weak upper stage: the long upper tank on one Torch. Proven while the player is back on the Board.
            Then(() =>
            {
                Do().Discard();
                Do().StepTank(1, 1);
            }, 2, Read);
            Shot("06_desk_weak_upper_stage_draft", Read);
            Then(() => Do().Prove(), 2, Read);
            Then(() => Do().Back(), 2, () => Landed(3));
            Shot("07_board_while_the_draft_is_proven", () => Company().Resolve<IProofActivityReader>().Current.Flights >= 5, 4);
            Then(() =>
            {
                LogDraftProofs("the weak-upper-stage draft, proven with the Board up");
                Company().Resolve<ICompanyFlow>().Go(CompanyScreen.Design);
            }, 2, Quiet);
            Shot("08_desk_weak_upper_stage_proof_report", Read);

            // A proof stopped: the request is taken back, so nobody flies it later.
            Then(() =>
            {
                Do().Discard();
                Do().StepTank(0, 2);
            }, 2, Read);
            Then(() => Do().Prove(), 2, Read);
            Then(() =>
            {
                Do().StopProving();
                Debug.Log($"PlayCapture: proof stopped — desk status {Desk().Proving.Status}, proofs still awaited {Company().Resolve<IProofQueue>().Pending(State()).Count}.");
            }, 2, () => Landed(3));
            Shot("09_desk_proof_stopped", Read, 30);
            Then(() => Debug.Log($"PlayCapture: twenty frames after the stop — proof under way: {Company().Resolve<IProofActivityReader>().Current.Running}, awaited " +
                                 $"{Company().Resolve<IProofQueue>().Pending(State()).Count}."), 20, Read);

            // A proposal on the sheet.
            Then(() =>
            {
                Do().Discard();
                DeskProposals proposals = Desk().Proposals;
                for (int i = 0; proposals != null && i < proposals.Proposals.Count; i++)
                {
                    DesignProposal p = proposals.Proposals[i];
                    Debug.Log($"PlayCapture: proposal {p.Tag}: {(p.Found ? Sheet(p.Sheet) + $", {Format().Speed(p.Estimate.SpeedToSpareMs)} to spare, {Format().Money(p.FlightCostM)} a flight" : "none found")}" +
                              $" (the search took {proposals.WorkMilliseconds.ToString("F0", CultureInfo.InvariantCulture)} ms on the desk's thread).");
                }

                Do().ChooseProposal(1);
            }, 2, ReadWithProposals);
            Shot("10_desk_proposal_on_the_sheet", Read);

            // Build the stretched block (proven above): the command, and back to the Board.
            Then(() =>
            {
                Do().Discard();
                Do().StepTank(0, 1);
            }, 2, Read);
            Then(() =>
            {
                double cash = State().CashM;
                Do().Build();
                DesignState design = State().Designs[0];
                Debug.Log($"PlayCapture: built — {design.Name} Block {design.Block} ({Sheet(design.Sheet)}), ready month {design.ReadyMonth}, cash {Format().Money(cash)} to " +
                          $"{Format().Money(State().CashM)}, screen {Company().Resolve<ICompanyScreenReader>().Screen}.");
                LogBoard("after the build");
            }, 2, Read);
            Shot("11_board_after_building_block_2", OnBoard, 20);
            return steps;
        }

        // ------------------------------------------------------------------ the Board's main-thread costs

        static double Milliseconds(Action action)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            action();
            return clock.Elapsed.TotalMilliseconds;
        }

        static string Ms(double milliseconds) => milliseconds.ToString("F1", CultureInfo.InvariantCulture) + " ms";

        /// <summary>What the Board's refresh reads, one read model at a time, then the refresh itself.</summary>
        static void TimeBoard(string when)
        {
            VContainer.IObjectResolver c = Company();
            int today = c.Resolve<ICompanyOverviewReader>().Company().Today;
            double jobs = Milliseconds(() => c.Resolve<IJobsBoardReader>().Jobs());
            double manifest = Milliseconds(() => c.Resolve<IManifestReader>().Rows());
            double timeline = Milliseconds(() => c.Resolve<ITimelineReader>().Markers(today, today + 60));
            double designs = Milliseconds(() => c.Resolve<IDesignDeskReader>().Designs());
            double tick = Milliseconds(() => c.Resolve<BoardPresenter>().Tick());
            Debug.Log($"PlayCapture: board main thread {when}: jobs {Ms(jobs)}, manifest {Ms(manifest)}, timeline {Ms(timeline)}, designs {Ms(designs)}, " +
                      $"the presenter's tick {Ms(tick)}.");
        }

        static void SignTimed()
        {
            foreach (JobView job in Company().Resolve<IJobsBoardReader>().Jobs())
            {
                if (job.Status == JobStatus.Open && (job.Fit.State == FitState.Fits || job.Fit.State == FitState.Marginal))
                {
                    string id = job.Id;
                    double sign = Milliseconds(() => Company().Resolve<IBoardCommands>().Sign(id));
                    double tick = Milliseconds(() => Company().Resolve<BoardPresenter>().Tick());
                    Debug.Log($"PlayCapture: board main thread signing {job.Title}: the command {Ms(sign)}, the refresh after it {Ms(tick)}.");
                }
            }
        }

        // ------------------------------------------------------------------ the desk's costs

        /// <summary>One change on the sheet: what the press and the frame after it cost on the main thread; the desk thread's share is logged when its reading is in.</summary>
        static void Change(string what, Action change)
        {
            VContainer.IObjectResolver c = Company();
            var presenter = c.Resolve<DesignDeskPresenter>();
            double press = Milliseconds(change);
            double frame = Milliseconds(presenter.Tick);
            IDesignDesk desk = c.Resolve<IDesignDesk>();
            bool already = desk.ReadingIsCurrent;
            s_changes.Add(what + "|" + press.ToString("R", CultureInfo.InvariantCulture) + "|" + frame.ToString("R", CultureInfo.InvariantCulture) + "|" + (already ? "1" : "0") +
                          "|" + Time.realtimeSinceStartupAsDouble.ToString("R", CultureInfo.InvariantCulture));
        }

        /// <summary>The changes measured, and the last reading's cost on the desk's thread (each step waits for its reading, so the last is that step's).</summary>
        static void LogChanges()
        {
            VContainer.IObjectResolver c = Company();
            IDeskReadings readings = c.Resolve<IDeskReadings>();
            double worst = 0;
            foreach (string row in s_changes)
            {
                string[] p = row.Split('|');
                double press = double.Parse(p[1], CultureInfo.InvariantCulture), frame = double.Parse(p[2], CultureInfo.InvariantCulture);
                worst = Math.Max(worst, press + frame);
                Debug.Log($"PlayCapture: desk change — {p[0]}: the press {Ms(press)} + the frame after it {Ms(frame)} on the main thread.");
            }

            Debug.Log($"PlayCapture: desk changes measured: {s_changes.Count}; the worst press + frame {Ms(worst)} on the main thread; the longest question put to the " +
                      $"desk's thread cost the main thread {Ms(readings.LongestAskMilliseconds)} (the copy of the company); the last reading took " +
                      $"{Ms(readings.Reading.WorkMilliseconds)} on the desk's thread.");
        }

        /// <summary>Logged by the desk's own reading as each comes in (the desk thread's cost of every sheet read).</summary>
        static int s_readingsLogged = -1;
        static DeskReading s_lastReading;

        static void LogReadings()
        {
            VContainer.IObjectResolver c = Company();
            if (c == null || s_scenario != DeskScenario)
            {
                return;
            }

            IDeskReadings readings = c.Resolve<IDeskReadings>();
            if (readings.Version == s_readingsLogged)
            {
                return;
            }

            s_readingsLogged = readings.Version;
            DeskReading reading = readings.Reading;
            if (reading != null && !ReferenceEquals(reading, s_lastReading))
            {
                s_lastReading = reading;
                Debug.Log($"PlayCapture: desk reading in — {Sheet(reading.Sheet)} at revision {reading.Revision}: {Ms(reading.WorkMilliseconds)} on the desk's thread.");
            }
        }

        static string Sheet(DesignSheet sheet) =>
            $"{sheet.Booster.EngineId}×{sheet.Booster.EngineCount} tank {sheet.Booster.TankSteps} / {sheet.Upper.EngineId}×{sheet.Upper.EngineCount} tank {sheet.Upper.TankSteps}";

        static void LogDesk(string what)
        {
            IDesignDesk desk = Company().Resolve<IDesignDesk>();
            var text = new StringBuilder();
            text.Append("PlayCapture: desk (").Append(what).Append(") ").Append(Sheet(desk.Draft)).Append(" — proving ").Append(desk.Proving.Status);
            foreach (DeskProofLeg leg in desk.Proving.Legs)
            {
                text.Append("; ").Append(leg.DestinationId).Append(": ").Append(leg.Rehearsals.Count).Append(" rehearsals, ")
                    .Append(leg.Rehearsals.Count(r => r.ReachedOrbit)).Append(" reached orbit");
            }

            Debug.Log(text.ToString());
            LogDraftProofs(what);
        }

        static void LogDraftProofs(string what)
        {
            foreach (DesignProof proof in State().Proofs)
            {
                if (proof.Block > 1)
                {
                    Debug.Log($"PlayCapture: proof ({what}) block {proof.Block} {Sheet(proof.Sheet)} to {proof.DestinationId}: {proof.Status}, verdict {proof.Verdict}, " +
                              $"{Format().Tonnes(proof.PayloadKg)} (estimate {Format().Tonnes(proof.EstimatePayloadKg)}, drawn for {Format().Tonnes(proof.DesignPayloadKg)}), reserve " +
                              $"{proof.ReserveMs.ToString("F0", CultureInfo.InvariantCulture)} m/s, short by {proof.VerdictShortByMs.ToString("F0", CultureInfo.InvariantCulture)} m/s, " +
                              $"thrust-to-weight {proof.VerdictThrustToWeight.ToString("F2", CultureInfo.InvariantCulture)}, {proof.Flights} flights.");
                }
            }
        }

        /// <summary>The desk's words, when it is up: every label of its three columns, for the log beside the picture.</summary>
        static void DeskWords(VisualElement desk, StringBuilder words)
        {
            if (desk == null || desk.resolvedStyle.display == DisplayStyle.None)
            {
                return;
            }

            words.Append(" || DESK");
            desk.Query<TextElement>().ForEach(t =>
            {
                if (!string.IsNullOrEmpty(t.text) && t.resolvedStyle.display != DisplayStyle.None)
                {
                    words.Append(" | ").Append(t.text);
                }
            });
        }
    }
}

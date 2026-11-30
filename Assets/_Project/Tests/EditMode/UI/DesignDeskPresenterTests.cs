using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Spatium.Company.Commands;
using Spatium.Company.Flight;
using Spatium.Company.Rules;
using Spatium.Company.Scenarios;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Gameplay.Company;
using Spatium.Gameplay.Company.Desk;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Proving;
using Spatium.Gameplay.Company.Session;
using Spatium.Services.Diagnostics;
using Spatium.Services.Input;
using Spatium.Tests.EditMode.Company;
using Spatium.UI.Company;
using Spatium.UI.Formatting;

namespace Spatium.Tests.EditMode.UI
{
    /// <summary>
    /// The design desk's presenter over the real desk and the company's own rules and read models (S8 T5), on the paper year with a
    /// recording view: a change to the sheet is the desk's draft and no command; a proposal goes on the sheet; a draft the parts cannot
    /// build says why and cannot be proven or built; Prove asks for the proofs, lists the rehearsals and reports; stopping takes the
    /// request back; Build issues the command and goes back to the Board.
    /// </summary>
    public sealed class DesignDeskPresenterTests
    {
        /// <summary>The booster engine count the test's parts cannot cluster, and what they say of it.</summary>
        const int UnbuildableEngines = 4;

        const string UnbuildableReason = "the thrust structure takes 5 or more engines, not 4";

        /// <summary>The paper estimator, with parts that refuse one cluster.</summary>
        sealed class PickyParts : IFlightEstimator
        {
            readonly IFlightEstimator _inner;

            public PickyParts(IFlightEstimator inner) => _inner = inner;

            public string ModelId => _inner.ModelId;
            public bool Proves(string destinationId) => _inner.Proves(destinationId);
            public string BuildProblem(FlightSheet sheet) => sheet.Stages[0].EngineCount == UnbuildableEngines ? UnbuildableReason : string.Empty;
            public FlightEstimate Estimate(FlightSheet sheet, string destinationId, double payloadKg) => _inner.Estimate(sheet, destinationId, payloadKg);
            public double MaxPayloadKg(FlightSheet sheet, string destinationId) => _inner.MaxPayloadKg(sheet, destinationId);
            public double PayloadWithMarginKg(FlightSheet sheet, string destinationId, double speedToSpareMs) => _inner.PayloadWithMarginKg(sheet, destinationId, speedToSpareMs);
            public double ShortfallChance(FlightSheet sheet, string destinationId, double payloadKg, double needed) => _inner.ShortfallChance(sheet, destinationId, payloadKg, needed);
        }

        sealed class Log : ILogService
        {
            public void Info(string source, string message)
            {
            }

            public void Warning(string source, string message)
            {
            }

            public void Error(string source, string message)
            {
            }

            public void Exception(string source, Exception exception) => throw exception;
        }

        /// <summary>Work done at once, on the calling thread; work that throws ends in <c>failed</c>, as the desk's own worker has it.</summary>
        sealed class InlineWorker : IDeskWorker
        {
            public void Run<T>(Func<T> work, Action<T, double> done, Action failed)
            {
                T result;
                try
                {
                    result = work();
                }
                catch (InvalidOperationException)
                {
                    failed();
                    return;
                }

                done(result, 0);
            }
        }

        /// <summary>The company's own desk reader, whose next reading of a draft can be made to throw.</summary>
        sealed class FaultyReader : Spatium.Company.Reading.IDesignDeskReader
        {
            readonly Spatium.Company.Reading.IDesignDeskReader _inner;
            public bool ThrowsNext;

            public FaultyReader(Spatium.Company.Reading.IDesignDeskReader inner) => _inner = inner;

            public IReadOnlyList<Spatium.Company.Reading.DesignView> Designs() => _inner.Designs();
            public Spatium.Company.Reading.DraftReadout Draft(string designId, DesignSheet draft, ProposalTarget target) => _inner.Draft(designId, draft, target);
            public IReadOnlyList<DesignProposal> Proposals(string designId, ProposalTarget target) => _inner.Proposals(designId, target);

            public Spatium.Company.Reading.DraftReadout Draft(CompanyState state, string designId, DesignSheet draft, ProposalTarget target)
            {
                if (ThrowsNext)
                {
                    ThrowsNext = false;
                    throw new InvalidOperationException("the reading could not be made");
                }

                return _inner.Draft(state, designId, draft, target);
            }

            public IReadOnlyList<DesignProposal> Proposals(CompanyState state, string designId, ProposalTarget target) => _inner.Proposals(state, designId, target);
            public Spatium.Company.Reading.SheetOptions Options() => _inner.Options();
        }

        /// <summary>The company's revision as the app's tracked session counts it: moved by whoever changes the year.</summary>
        sealed class Revision : ICompanyRevision
        {
            int ICompanyRevision.Revision => Value;
            public int Value;
        }

        /// <summary>The screens' commands on the rig (which proves a built block at once, as the app's proof service does in time).</summary>
        sealed class RigCommands : ICompanyCommands
        {
            readonly CompanyRig _rig;
            readonly Revision _revision;

            public RigCommands(CompanyRig rig, Revision revision)
            {
                _rig = rig;
                _revision = revision;
            }

            public CommandResult Do(ICompanyCommand command)
            {
                CommandResult result = _rig.Do(command);
                if (result.Accepted)
                {
                    _revision.Value++;
                }

                return result;
            }

            public bool Undo() => false;

            public RunResult Run() => new RunResult(false, 0, Array.Empty<string>());
        }

        /// <summary>A proof service that asks for the proofs as the real one does, then holds them until the test lands rehearsals and finishes.</summary>
        sealed class HeldProofs : IProofService, IProofActivityReader
        {
            readonly CompanyRig _rig;
            readonly Revision _revision;
            readonly List<ProofRehearsal> _landed = new List<ProofRehearsal>();
            ProofActivity _logged = ProofActivity.Idle;
            UniTaskCompletionSource _held;

            public HeldProofs(CompanyRig rig, Revision revision)
            {
                _rig = rig;
                _revision = revision;
            }

            public ProofActivity Current { get; private set; } = ProofActivity.Idle;

            public ProofActivity Rehearsals(List<ProofRehearsal> into)
            {
                into.Clear();
                into.AddRange(_landed);
                return _logged;
            }

            public UniTask ProvePending(CancellationToken cancellation) => UniTask.CompletedTask;

            public IReadOnlyList<string> Withdraw(string designId, DesignSheet sheet)
            {
                CommandResult withdrawn = _rig.Session.Apply(new WithdrawProof(designId, sheet));
                if (withdrawn.Accepted)
                {
                    _revision.Value++;
                }

                return withdrawn.Reasons;
            }

            public async UniTask<IReadOnlyList<string>> Prove(string designId, DesignSheet sheet, CancellationToken cancellation)
            {
                CommandResult asked = _rig.Session.Apply(new RequestProof(designId, sheet));
                if (!asked.Accepted)
                {
                    return asked.Reasons;
                }

                _revision.Value++;
                _held = new UniTaskCompletionSource();
                await _held.Task.AttachExternalCancellation(cancellation);
                return Array.Empty<string>();
            }

            /// <summary>A rehearsal of the first proof still awaited lands.</summary>
            public void Land(bool reachedOrbit, double reserveMs, double shortByMs)
            {
                ProofTicket ticket = _rig.ProofQueue.Pending(_rig.State)[0];
                var rehearsal = new ProofRehearsal(_landed.Count + 1, 1000, 60 - _landed.Count, 0.05, 30000, reachedOrbit ? FlightBeat.Orbit : FlightBeat.UpperBurn,
                    reachedOrbit, reserveMs, shortByMs, string.Empty);
                _landed.Add(rehearsal);
                double best = _landed.Where(r => r.ReachedOrbit).Select(r => r.ReserveMs).DefaultIfEmpty(double.NaN).Max();
                _logged = Current = new ProofActivity(ticket.Fingerprint, ticket.DestinationId, ticket.DesignId, ticket.Block, "trim", _landed.Count, 12, rehearsal, best,
                    double.IsNaN(best) ? 0 : 1000);
            }

            /// <summary>The proofs are in: the rig's stand-in answers every ticket, as commands.</summary>
            public void Finish()
            {
                _rig.AcceptPendingProofs();
                _revision.Value++;
                Current = ProofActivity.Idle;
                _held.TrySetResult();
            }
        }

        sealed class Keys : ICompanyInput
        {
            public CompanyInputFrame Next;

            public CompanyInputFrame Read()
            {
                CompanyInputFrame frame = Next;
                Next = default;
                return frame;
            }
        }

        sealed class Flow : ICompanyFlow
        {
            readonly ICompanyScreenControl _screens;
            public readonly List<CompanyScreen> Went = new List<CompanyScreen>();

            public Flow(ICompanyScreenControl screens) => _screens = screens;

            public void Go(CompanyScreen screen)
            {
                Went.Add(screen);
                _screens.Show(screen);
            }
        }

        /// <summary>The view as a record of what it was last told.</summary>
        sealed class View : IDesignDeskView
        {
            public bool Visible;
            public DeskSheet Sheet;
            public RocketOutline Draft, Built;
            public DeskPerformance Performance;
            public IReadOnlyList<DeskJob> Jobs = Array.Empty<DeskJob>();
            public string Warning = string.Empty, Message = string.Empty;
            public IReadOnlyList<DeskProposalCard> Cards = Array.Empty<DeskProposalCard>();
            public DeskProofPanel Proof;
            public DeskActions Actions;

            /// <summary>Times the sheet was filled: once per fill of the whole desk.</summary>
            public int Fills;

#pragma warning disable CS0067 // The tests drive the presenter's own commands; a view's events are the real view's to raise.
            public event Action<int, string> EngineChosen;
            public event Action<int, int> EnginesStepped;
            public event Action<int, int> TankStepped;
            public event Action<string> NoseChosen;
            public event Action<string> QualifyClicked;
            public event Action<string> JobChosen;
            public event Action<int> ProposalChosen;
            public event Action ProveClicked;
            public event Action BuildClicked;
            public event Action DiscardClicked;
            public event Action BackClicked;
            public event Action<int> ProposalHovered;
            public event Action<string> ActionHovered;
#pragma warning restore CS0067

            public bool TryBind() => true;
            public void SetVisible(bool visible) => Visible = visible;

            public void SetLabels(string engine, string engines, string tankLength, string recovery, string throwAway, string bringBackLater, string noseCover,
                string cost, string engineLines)
            {
            }

            public void SetSheet(DeskSheet sheet)
            {
                Sheet = sheet;
                Fills++;
            }

            public void SetSilhouette(RocketOutline draft, RocketOutline built, double tallestMetres, string caption)
            {
                Draft = draft;
                Built = built;
            }

            public void SetPerformance(DeskPerformance performance) => Performance = performance;
            public void SetJobs(string title, IReadOnlyList<DeskJob> jobs) => Jobs = jobs;
            public void SetWarning(string text, DeskTone tone) => Warning = text;
            public void SetProposals(string heading, string target, IReadOnlyList<DeskProposalCard> cards, string waiting) => Cards = cards;
            public void SetProof(DeskProofPanel panel) => Proof = panel;
            public void SetActions(DeskActions actions) => Actions = actions;
            public void SetMessage(string text, DeskTone tone) => Message = text;
        }

        /// <summary>The desk on the paper year, its screen up and its first readings in.</summary>
        sealed class Desk
        {
            public readonly CompanyRig Rig = new CompanyRig(new YearOneScenario(), null, inner => new PickyParts(inner));
            public readonly View View = new View();
            public readonly Keys Keys = new Keys();
            public readonly Revision Revision = new Revision();
            public readonly HeldProofs Proofs;
            public readonly FaultyReader Reader;
            public readonly Flow Flow;
            public readonly IDesignDesk Model;
            public readonly DesignDeskPresenter Presenter;

            public Desk()
            {
                Rig.Start("desk");
                Proofs = new HeldProofs(Rig, Revision);
                var commands = new RigCommands(Rig, Revision);
                var screens = new CompanyScreenBoard();
                Flow = new Flow(screens);
                Reader = new FaultyReader(Rig.Desk);
                var readings = new DeskReadings(Rig.Source, Rig.Walker, Revision, Reader, new InlineWorker());
                var proving = new DeskProving(Proofs, Proofs, Rig.Source, new Log());
                Model = new DesignDesk(new DeskSources(Rig.Scenario, Rig.Source, Revision, Rig.EngineLines, readings), proving, commands);
                var names = new BoardNames(Rig.Scenario, new CompanyFormatter(Rig.Calendar), Rig.Record, Rig.Desk);
                var quiet = new Spatium.Gameplay.Company.Playtest.NullPlaytestFacts();
                Presenter = new DesignDeskPresenter(View, Model, new DeskPanels(Model, names), new DeskScreen(screens, Flow, Keys,
                    new Spatium.Gameplay.Company.Playtest.ScreenFacts(quiet, quiet, quiet)));
                screens.Show(CompanyScreen.Design);
                Frame();
            }

            /// <summary>A frame, and one more for what the first one asked for to be shown.</summary>
            public void Frame()
            {
                Presenter.Tick();
                Presenter.Tick();
            }

            public DesignState Design => Rig.State.Designs[0];

            public IEnumerable<ICompanyCommand> Decisions => Rig.Session.History.Where(c => c.Source == CommandSource.Player);
        }

        [Test]
        public void A_step_on_the_sheet_changes_the_draft_and_the_numbers_at_once_and_issues_no_command()
        {
            var desk = new Desk();
            Assert.That(desk.View.Visible, Is.True);
            Assert.That(desk.View.Performance.Stale, Is.False);
            string before = desk.View.Performance.Rows[0].Payload;
            int steps = desk.Design.Sheet.Booster.TankSteps, decisions = desk.Decisions.Count();
            double height = desk.View.Draft.Height;
            Assert.That(desk.View.Actions.CanBuild, Is.False, "nothing changed: nothing to build");

            desk.Presenter.StepTank(0, 1);
            desk.Frame();

            Assert.That(desk.Model.Draft.Booster.TankSteps, Is.EqualTo(steps + 1));
            Assert.That(desk.Design.Sheet.Booster.TankSteps, Is.EqualTo(steps), "the block as built is untouched");
            Assert.That(desk.Decisions.Count(), Is.EqualTo(decisions), "a draft is the desk's own: no command");
            Assert.That(desk.View.Performance.Stale, Is.False, "the reading of the new sheet is in");
            Assert.That(desk.View.Performance.Rows[0].Payload, Is.Not.EqualTo(before), "what it would carry moved with the sheet");
            Assert.That(desk.View.Performance.Rows[0].PayloadWas, Does.Contain(before.Split(' ')[0]), "beside the block as built");
            Assert.That(desk.View.Sheet.Booster.Tank.Was, Is.Not.Empty);
            Assert.That(desk.View.Draft.Height, Is.GreaterThan(height), "the drawing grew with the tank");
            Assert.That(desk.View.Built, Is.Not.Null, "the block as built is ghosted behind the draft");
            Assert.That(desk.View.Actions.CanProve && desk.View.Actions.CanBuild, Is.True);
            Assert.That(desk.View.Jobs, Is.Not.Empty, "the open jobs are judged on the draft");

            desk.Presenter.Discard();
            desk.Frame();
            Assert.That(desk.Model.Changed, Is.False);
            Assert.That(desk.View.Performance.Rows[0].Payload, Is.EqualTo(before));
        }

        [Test]
        public void A_proposal_of_the_chief_engineers_goes_on_the_sheet()
        {
            var desk = new Desk();
            Assert.That(desk.View.Cards.Count, Is.EqualTo(3), "cheap, capable, reliable");
            DeskProposals proposals = desk.Model.Proposals;
            int pick = Enumerable.Range(0, 3).First(i => proposals.Proposals[i].Found && !proposals.Proposals[i].Sheet.SameAs(desk.Design.Sheet));
            Assert.That(desk.View.Cards[pick].Quote, Does.StartWith("\"").And.EndWith("\""), "in the engineer's voice");

            desk.Presenter.ChooseProposal(pick);
            desk.Frame();

            Assert.That(desk.Model.Draft.SameAs(proposals.Proposals[pick].Sheet), Is.True);
            Assert.That(desk.View.Cards[pick].OnDesk, Is.True);
            Assert.That(desk.View.Cards[pick].Tag, Does.EndWith(DeskText.OnTheDesk));
            Assert.That(desk.View.Performance.Stale, Is.False);
        }

        [Test]
        public void A_draft_the_parts_cannot_build_says_why_and_can_be_neither_proven_nor_built()
        {
            var desk = new Desk();
            int decisions = desk.Decisions.Count();
            desk.Presenter.StepEngines(0, UnbuildableEngines - desk.Design.Sheet.Booster.EngineCount);
            desk.Frame();

            Assert.That(desk.Model.Draft.Booster.EngineCount, Is.EqualTo(UnbuildableEngines));
            Assert.That(desk.View.Warning, Does.Contain(UnbuildableReason));
            Assert.That(desk.View.Actions.CanProve, Is.False);
            Assert.That(desk.View.Actions.CanBuild, Is.False);

            desk.Presenter.Prove();
            desk.Presenter.Build();
            desk.Keys.Next = new CompanyInputFrame(true, false, false, false, false, false);
            desk.Frame();
            Assert.That(desk.Decisions.Count(), Is.EqualTo(decisions), "neither the button nor Enter asks anything of the company");
            Assert.That(desk.Model.Proving.Status, Is.EqualTo(DeskProofStatus.None));
        }

        [Test]
        public void Prove_asks_for_the_drafts_proofs_lists_the_rehearsals_as_they_land_and_reports_what_was_proven()
        {
            var desk = new Desk();
            desk.Presenter.StepTank(1, 1);
            desk.Frame();
            DesignSheet draft = desk.Model.Draft.Copy();

            desk.Presenter.Prove();
            desk.Frame();

            var asked = desk.Decisions.Last() as RequestProof;
            Assert.That(asked, Is.Not.Null, "Prove is a command: a request for proofs, nothing built");
            Assert.That(asked.Sheet.SameAs(draft), Is.True);
            Assert.That(desk.Design.Block, Is.EqualTo(1));
            Assert.That(desk.View.Actions.Proving, Is.True);
            Assert.That(desk.View.Actions.CanBuild, Is.False);

            int fills = desk.View.Fills;
            desk.Proofs.Land(false, 0, 60);
            desk.Frame();
            desk.Proofs.Land(true, 143, 0);
            desk.Frame();
            Assert.That(desk.View.Fills, Is.EqualTo(fills), "a rehearsal landing fills its list, not the whole desk (gate-4 A-S6)");

            Assert.That(desk.View.Proof.Rows.Count, Is.EqualTo(2), "a row a rehearsal");
            Assert.That(desk.View.Proof.Rows[0].Outcome, Does.Contain("fell short by 60 m/s"));
            Assert.That(desk.View.Proof.Rows[1].Outcome, Does.Contain("reached orbit").And.Contain("143 m/s to spare"));
            Assert.That(desk.View.Proof.Rows[1].Best, Is.True);
            Assert.That(desk.View.Proof.Progress, Does.Contain("rehearsal 2 of 12").And.Contain("143 m/s"));

            desk.Presenter.StepTank(0, 1);
            desk.Frame();
            Assert.That(desk.Model.Draft.SameAs(draft), Is.True, "the sheet is not changed under a proof that flies");

            desk.Proofs.Finish();
            desk.Frame();

            Assert.That(desk.Model.Proving.Status, Is.EqualTo(DeskProofStatus.Done));
            Assert.That(desk.View.Actions.Proving, Is.False);
            // The paper rocket reaches low orbit and not every orbit: the report's title says a proof refused it somewhere, when one did.
            bool refused = desk.Rig.State.Proofs.Any(p => p.Block == 2 && p.Status == ProofStatus.Refused);
            Assert.That(desk.View.Proof.Title, Is.EqualTo(refused ? DeskText.ReportTitleRefused : DeskText.ReportTitleProven));
            Assert.That(desk.View.Proof.Rows, Is.Empty, "the report replaces the rehearsals");
            Assert.That(desk.View.Proof.Report.Select(f => f.Value), Has.Some.Contains("proven. The hall estimated"));
            Assert.That(desk.View.Performance.Rows[0].Payload, Does.EndWith("proven"));
            Assert.That(desk.View.Actions.CanProve, Is.False, "everything the flight side proves is proven");
            Assert.That(desk.View.Actions.CanBuild, Is.True);
        }

        [Test]
        public void Stopping_a_proof_takes_the_request_back_and_keeps_the_draft()
        {
            var desk = new Desk();
            desk.Presenter.StepTank(1, 1);
            desk.Frame();
            DesignSheet draft = desk.Model.Draft.Copy();
            desk.Presenter.Prove();
            desk.Frame();
            Assert.That(desk.Rig.ProofQueue.Pending(desk.Rig.State).Any(t => t.Block == 2), Is.True);

            // Esc: out of the proof first, not out of the desk.
            desk.Keys.Next = new CompanyInputFrame(false, false, false, false, false, true);
            desk.Frame();

            Assert.That(desk.Model.Proving.Status, Is.EqualTo(DeskProofStatus.Cancelled));
            Assert.That(desk.Rig.Session.History.Last(), Is.InstanceOf<WithdrawProof>(), "taken back by command");
            Assert.That(desk.Decisions.Last(), Is.InstanceOf<RequestProof>(), "the last decision is still the Prove: Undo takes that back, not the stop (gate-4 A-S2)");
            Assert.That(desk.Rig.ProofQueue.Pending(desk.Rig.State).Any(t => t.Block == 2), Is.False, "nobody flies it later");
            Assert.That(desk.Model.Draft.SameAs(draft), Is.True);
            Assert.That(desk.Flow.Went, Is.Empty);
            Assert.That(desk.View.Message, Is.EqualTo(DeskText.ProofCancelled));
            Assert.That(desk.View.Actions.CanProve, Is.True, "it can be asked again");
        }

        /// <summary>Gate-4 A-S4: one reading that throws is one reading lost — the next change to the sheet is read and shown.</summary>
        [Test]
        public void A_reading_that_throws_does_not_stop_the_desks_readings()
        {
            var desk = new Desk();
            string before = desk.View.Performance.Rows[0].Payload;

            desk.Reader.ThrowsNext = true;
            desk.Presenter.StepTank(0, 1);
            desk.Frame();
            Assert.That(desk.Reader.ThrowsNext, Is.False, "the reading was asked for, and threw");
            Assert.That(desk.Model.ReadingIsCurrent, Is.False, "the desk has no reading of the new sheet");

            desk.Presenter.StepTank(0, 1);
            desk.Frame();
            Assert.That(desk.Model.ReadingIsCurrent, Is.True, "the next sheet is read");
            Assert.That(desk.View.Performance.Stale, Is.False);
            Assert.That(desk.View.Performance.Rows[0].Payload, Is.Not.EqualTo(before));
        }

        [Test]
        public void Build_issues_the_command_for_the_draft_and_goes_back_to_the_Board()
        {
            var desk = new Desk();
            desk.Presenter.StepTank(0, 1);
            desk.Frame();
            DesignSheet draft = desk.Model.Draft.Copy();
            Assert.That(desk.View.Actions.Build, Does.StartWith("Build Block 2 — $").And.Contain("ready in"), "the refit's cost and time are on the button");
            double cash = desk.Rig.State.CashM;

            desk.Presenter.Build();

            var built = desk.Decisions.Last() as CommitDesignBlock;
            Assert.That(built, Is.Not.Null);
            Assert.That(built.Sheet.SameAs(draft), Is.True);
            Assert.That(desk.Design.Block, Is.EqualTo(2));
            Assert.That(desk.Design.Sheet.SameAs(draft), Is.True);
            Assert.That(desk.Rig.State.CashM, Is.LessThan(cash), "the change is paid for");
            Assert.That(desk.Flow.Went, Is.EqualTo(new[] { CompanyScreen.Board }));

            desk.Frame();
            Assert.That(desk.View.Visible, Is.False, "the desk is down with its screen");
            Assert.That(desk.Model.Changed, Is.False, "the desk holds the new block, unchanged");
        }
    }
}

using System;
using System.Collections.Generic;
using Spatium.Company.Flight;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.State;
using Spatium.Gameplay.Company.Desk;
using Spatium.Gameplay.Company.Proving;
using Spatium.UI.Formatting;

namespace Spatium.UI.Company
{
    /// <summary>
    /// The design desk's panels in words (year-one UX §4; S8 T5): from the desk's state — the draft, the reading of it, the proposals, the
    /// proof — to what each panel of the view shows, and whether Prove and Build may be pressed. It decides nothing about the company:
    /// the words are <see cref="DeskText"/>'s, the numbers <see cref="ICompanyFormatter"/>'s, the facts the read models'.
    /// </summary>
    public interface IDeskPanels
    {
        /// <summary>A proof can be asked when the draft can be built and a destination the flight side proves has no proof yet.</summary>
        bool CanProve { get; }

        /// <summary>The draft can be built: read as it stands, nothing refuses it, and no proof of it flies.</summary>
        bool CanBuild { get; }

        /// <summary>Fills every panel of the view from the desk as it stands, with the presenter's last message.</summary>
        void Fill(IDesignDeskView view, string message, DeskTone tone);

        /// <summary>Fills the proof panel only (a rehearsal landed: nothing else on the desk moved).</summary>
        void FillProof(IDesignDeskView view);
    }

    public sealed class DeskPanels : IDeskPanels
    {
        /// <summary>Rehearsal rows shown at once (the newest; the panel has no room for a whole proof's sixty).</summary>
        const int RehearsalRows = 10;

        /// <summary>A payload change under this is no change worth a colour, kg.</summary>
        const double PayloadChangeShown = 50.0;

        readonly IDesignDesk _desk;
        readonly BoardNames _names;

        public DeskPanels(IDesignDesk desk, BoardNames names)
        {
            _desk = desk ?? throw new ArgumentNullException(nameof(desk));
            _names = names ?? throw new ArgumentNullException(nameof(names));
        }

        ICompanyFormatter F => _names.Format;

        /// <summary>The reading of the draft as it stands, or null while it is being read.</summary>
        DraftReadout Current => _desk.ReadingIsCurrent ? _desk.Reading.Readout : null;

        int DraftBlock => _desk.Changed ? _desk.Block + 1 : _desk.Block;

        public bool CanProve => Provable(out _);

        public bool CanBuild
        {
            get
            {
                DraftReadout readout = Current;
                return readout != null && readout.BuildRefusals.Count == 0 && _desk.Proving.Status != DeskProofStatus.Running;
            }
        }

        bool Provable(out bool allProven)
        {
            allProven = false;
            DraftReadout readout = Current;
            if (readout == null || readout.SheetProblems.Count > 0 || _desk.Proving.Status == DeskProofStatus.Running)
            {
                return false;
            }

            bool awaited = false, proof = false;
            foreach (PerformanceRow row in readout.Performance)
            {
                awaited |= row.Basis == PerformanceBasis.Unrequested || row.Basis == PerformanceBasis.Awaited || row.Basis == PerformanceBasis.Stale;
                proof |= row.Basis == PerformanceBasis.Proven || row.Basis == PerformanceBasis.Refused;
            }

            allProven = proof && !awaited;
            return awaited;
        }

        public void Fill(IDesignDeskView view, string message, DeskTone tone)
        {
            if (_desk.Draft == null)
            {
                return;
            }

            DraftReadout latest = _desk.Reading?.Readout, current = Current;
            bool proving = _desk.Proving.Status == DeskProofStatus.Running;
            var words = new DeskWords(_names, _desk.Options, _desk.Built, _desk.Target != null ? _desk.Target.Title : string.Empty,
                _desk.Target != null ? _desk.Target.DestinationId : string.Empty);

            view.SetSheet(Sheet(current, !proving));
            Silhouette(view, words);
            view.SetPerformance(Performance(latest, current == null));
            view.SetJobs(DeskText.Jobs, Jobs(latest));
            Warning(view, latest);
            Proposals(view, words);
            view.SetProof(Proof(current));
            view.SetActions(Actions(current, proving));
            view.SetMessage(message, tone);
        }

        public void FillProof(IDesignDeskView view)
        {
            if (_desk.Draft != null)
            {
                view.SetProof(Proof(Current));
            }
        }

        // ---- The sheet and the drawing ---------------------------------------------------------------------------------------------------

        DeskSheet Sheet(DraftReadout readout, bool editable)
        {
            DesignSheet draft = _desk.Draft, built = _desk.Built;
            SheetOptions options = _desk.Options;
            var nose = new List<DeskChip>();
            if (options != null)
            {
                foreach (string id in options.FairingIds)
                {
                    nose.Add(new DeskChip(id, _names.Fairing(id), id == draft.FairingId));
                }
            }
            else
            {
                nose.Add(new DeskChip(draft.FairingId, _names.Fairing(draft.FairingId), true));
            }

            var lines = new List<string>();
            foreach (EngineLineView engine in _desk.Engines)
            {
                if (draft.Uses(engine.Id) || engine.Qualified || engine.Qualifying)
                {
                    lines.Add(DeskText.EngineLine(F, engine));
                }
            }

            string note = draft.Booster.EngineId == draft.Upper.EngineId
                ? DeskText.OneEngine + " " + DeskText.Grounding(_names.Engine(draft.Booster.EngineId))
                : DeskText.Grounding(_names.Engine(draft.Booster.EngineId));
            bool priced = readout != null && readout.CostToBuild != null;
            string cost = priced ? F.Money(readout.CostToBuild.TotalM) : DeskText.Working;
            string costWas = priced && _desk.Changed && readout.PreviousCostToBuild != null ? DeskText.Was(F.Money(readout.PreviousCostToBuild.TotalM)) : string.Empty;
            return new DeskSheet(DeskText.Title(_desk.DesignName, DraftBlock), _desk.Changed ? DeskText.DraftOf(_desk.Block) : DeskText.AsBuilt,
                Stage(DeskText.Booster, draft.Booster, built.Booster, options?.Booster), Stage(DeskText.Upper, draft.Upper, built.Upper, options?.Upper), nose, cost,
                costWas, note, lines, editable);
        }

        DeskStage Stage(string heading, StageDesign draft, StageDesign built, StageOptions options)
        {
            var chips = new List<DeskChip>();
            EngineLineView chosen = null;
            foreach (EngineLineView engine in _desk.Engines)
            {
                if (engine.Id == draft.EngineId)
                {
                    chosen = engine;
                }

                if (options == null ? engine.Id == draft.EngineId : Contains(options.EngineIds, engine.Id))
                {
                    chips.Add(new DeskChip(engine.Id, DeskText.EngineChip(F, engine), engine.Id == draft.EngineId));
                }
            }

            bool needs = chosen != null && !chosen.Qualified;
            bool offer = needs && !chosen.Qualifying;
            int most = options != null ? options.MaxEngines : draft.EngineCount;
            int steps = options != null ? options.TankLengthsM.Count : draft.TankSteps;
            string Length(int step) => options != null && step >= 1 && step <= options.TankLengthsM.Count ? F.Metres(options.TankLengthsM[step - 1]) : DeskText.Working;
            return new DeskStage(heading, chips, needs ? DeskText.QualifyNote(F, chosen) : string.Empty, offer ? chosen.Id : string.Empty,
                offer ? DeskText.QualifyButton(chosen) : string.Empty,
                new DeskStepper(F.Count(draft.EngineCount), draft.EngineCount != built.EngineCount ? DeskText.Was(F.Count(built.EngineCount)) : string.Empty,
                    draft.EngineCount > 1, draft.EngineCount < most),
                new DeskStepper(Length(draft.TankSteps), draft.TankSteps != built.TankSteps ? DeskText.Was(Length(built.TankSteps)) : string.Empty,
                    draft.TankSteps > 1, draft.TankSteps < steps));
        }

        void Silhouette(IDesignDeskView view, DeskWords words)
        {
            SheetOptions options = _desk.Options;
            if (options == null)
            {
                return;
            }

            RocketOutline draft = Outline(_desk.Draft, words, options);
            RocketOutline built = _desk.Changed ? Outline(_desk.Built, words, options) : null;
            var tallest = new DesignSheet(new StageDesign(_desk.Draft.Booster.EngineId, 1, options.Booster.TankLengthsM.Count),
                new StageDesign(_desk.Draft.Upper.EngineId, 1, options.Upper.TankLengthsM.Count), _desk.Draft.FairingId);
            string caption = DeskText.Title(_desk.DesignName, DraftBlock) + " · " + F.Metres(draft.Height) + " tall" +
                             (built != null ? " · Block " + F.Count(_desk.Block) + " behind it · " + F.Metres(built.Height) : string.Empty) + ". " +
                             DeskText.SilhouetteScale;
            view.SetSilhouette(draft, built, Outline(tallest, words, options).Height, caption);
        }

        /// <summary>The sheet as the drawing takes it: each stage's tank length and width from the sheet's ranges, its engines, and the nose cover.</summary>
        static RocketOutline Outline(DesignSheet sheet, DeskWords words, SheetOptions options) => RocketOutline.Of(new[]
        {
            new OutlineStage(words.TankLength(0, sheet.Booster.TankSteps), options.Booster.DiameterM, sheet.Booster.EngineCount),
            new OutlineStage(words.TankLength(1, sheet.Upper.TankSteps), options.Upper.DiameterM, sheet.Upper.EngineCount),
        }, !string.IsNullOrEmpty(sheet.FairingId));

        // ---- What it carries ---------------------------------------------------------------------------------------------------------

        DeskPerformance Performance(DraftReadout readout, bool stale)
        {
            bool changed = _desk.Changed;
            var columns = new[] { DeskText.Destination, DeskText.Payload, DeskText.Change, DeskText.Spare, DeskText.PerKg, "▲ " + _names.RivalShortName.ToUpperInvariant() };
            var rows = new List<DeskPerformanceRow>();
            var facts = new List<DeskFact>();
            string title = DeskText.PerformanceTitle(DraftBlock, changed);
            if (readout == null)
            {
                return new DeskPerformance(title, columns, rows, string.Empty, facts, true);
            }

            foreach (PerformanceRow row in readout.Performance)
            {
                double delta = row.PayloadKg - row.PreviousPayloadKg;
                rows.Add(new DeskPerformanceRow(row.DestinationName, DeskText.PayloadWithBasis(F, row.PayloadKg, row.Basis),
                    changed ? DeskText.Was(F.Tonnes(row.PreviousPayloadKg)) : string.Empty, changed ? F.SignedTonnes(delta) : "—",
                    !changed || Math.Abs(delta) < PayloadChangeShown ? DeskTone.Plain : delta > 0 ? DeskTone.Good : DeskTone.Bad,
                    DeskText.SpareAtBuiltLoad(F, row, changed), DeskText.SpareLoad(F, row, changed), row.CostPerKg.HasValue ? F.PerKg(row.CostPerKg.Value) : "—",
                    changed && row.PreviousCostPerKg.HasValue ? DeskText.Was(F.PerKg(row.PreviousCostPerKg.Value)) : string.Empty,
                    row.RivalCostPerKg.HasValue ? F.PerKg(row.RivalCostPerKg.Value) : "—"));
            }

            if (readout.SheetProblems.Count == 0 && readout.CostToBuild != null)
            {
                Facts(readout, changed, facts);
            }

            return new DeskPerformance(title, columns, rows, rows.Count > 0 ? DeskText.Footnote(_desk.Block) : string.Empty, facts, stale);
        }

        void Facts(DraftReadout readout, bool changed, List<DeskFact> facts)
        {
            facts.Add(new DeskFact(DeskText.CostAFlight, F.Money(readout.CostToBuild.TotalM),
                changed && readout.PreviousCostToBuild != null ? DeskText.Was(F.Money(readout.PreviousCostToBuild.TotalM)) : string.Empty, DeskTone.Plain));
            facts.Add(new DeskFact(DeskText.RefitLabel, DeskText.Refit(F, readout.Change), string.Empty, DeskTone.Plain));
            bool heavy = readout.LiftoffThrustToWeight < readout.LiftoffFloor;
            facts.Add(new DeskFact(DeskText.LiftoffLabel, F.Ratio(readout.LiftoffThrustToWeight) + DeskText.LiftoffTone(readout.LiftoffThrustToWeight, readout.LiftoffFloor),
                string.Empty, readout.LiftoffThrustToWeight < 1 ? DeskTone.Bad : heavy ? DeskTone.Caution : DeskTone.Plain));
            facts.Add(new DeskFact("(" + DeskText.LiftoffGloss + ")", string.Empty, string.Empty, DeskTone.Plain));
            facts.Add(new DeskFact(DeskText.UpperStageLabel, F.Ratio(readout.UpperThrustToWeight) + DeskText.UpperStageNote(readout.UpperThrustToWeight), string.Empty,
                readout.UpperThrustToWeight < 1 ? DeskTone.Caution : DeskTone.Plain));
            facts.Add(new DeskFact(DeskText.FirstTimeLabel, DeskText.FirstTime(readout.FirstTimeItems), string.Empty,
                readout.FirstTimeItems.Count > 0 ? DeskTone.Caution : DeskTone.Good));
        }

        List<DeskJob> Jobs(DraftReadout readout)
        {
            var jobs = new List<DeskJob>();
            if (readout == null || readout.JobFits == null)
            {
                return jobs;
            }

            foreach (DraftJobFit job in readout.JobFits)
            {
                jobs.Add(new DeskJob(job.JobId, DeskText.JobLine(F, job, _names.Destination(job.DestinationId)), DeskText.JobFit(F, job, _desk.Block, _desk.Changed),
                    Tone(job.Fit.State), _desk.Target != null && _desk.Target.JobId == job.JobId));
            }

            return jobs;
        }

        /// <summary>The one table from a fit state to its tone.</summary>
        static DeskTone Tone(FitState state)
        {
            switch (state)
            {
                case FitState.Fits: return DeskTone.Good;
                case FitState.Marginal: return DeskTone.Caution;
                default: return DeskTone.Bad;
            }
        }

        // ---- The chief engineer ------------------------------------------------------------------------------------------------------

        /// <summary>Her plain warning: the draft cannot be built, cannot leave the pad, carries nothing to the target, or has a weak upper stage.</summary>
        void Warning(IDesignDeskView view, DraftReadout readout)
        {
            if (readout == null)
            {
                return;
            }

            if (readout.SheetProblems.Count > 0)
            {
                view.SetWarning(DeskText.CannotBuild(string.Join(" ", readout.SheetProblems)), DeskTone.Bad);
                return;
            }

            if (readout.LiftoffThrustToWeight < readout.LiftoffFloor)
            {
                view.SetWarning(DeskText.CannotLiftOff(F, readout.LiftoffThrustToWeight, readout.LiftoffFloor), DeskTone.Bad);
                return;
            }

            if (_desk.Target != null)
            {
                foreach (PerformanceRow row in readout.Performance)
                {
                    if (row.DestinationId == _desk.Target.DestinationId && row.PayloadKg <= 0)
                    {
                        view.SetWarning(DeskText.CarriesNothing(row.DestinationName), DeskTone.Bad);
                        return;
                    }
                }
            }

            if (readout.UpperThrustToWeight > 0 && readout.UpperThrustToWeight < 1)
            {
                view.SetWarning(DeskText.WeakUpperStage(F, readout.UpperThrustToWeight), DeskTone.Caution);
                return;
            }

            view.SetWarning(string.Empty, DeskTone.Plain);
        }

        void Proposals(IDesignDeskView view, DeskWords words)
        {
            string heading = DeskText.EngineerHeading(_names.ChiefEngineer);
            DeskTarget target = _desk.Target;
            var cards = new List<DeskProposalCard>();
            if (target == null)
            {
                view.SetProposals(heading, DeskText.NoTarget, cards, string.Empty);
                return;
            }

            string aim = DeskText.For(F, target.Title, target.PayloadKg, _names.Destination(target.DestinationId));
            DeskProposals proposals = _desk.Proposals;
            if (proposals == null || _desk.Options == null)
            {
                view.SetProposals(heading, aim, cards, DeskText.EngineerAtWork);
                return;
            }

            for (int i = 0; i < proposals.Proposals.Count; i++)
            {
                DesignProposal proposal = proposals.Proposals[i];
                bool onDesk = i == _desk.ProposalOnDesk;
                cards.Add(new DeskProposalCard(DeskText.Tag(proposal.Tag) + (onDesk ? DeskText.OnTheDesk : string.Empty),
                    proposal.Found ? DeskText.ARocket(F, proposal.FlightCostM) : string.Empty, DeskText.Quote(F, proposal, words), onDesk, proposal.Found));
            }

            view.SetProposals(heading, aim, cards, string.Empty);
        }

        // ---- The proof and the buttons -----------------------------------------------------------------------------------------------

        /// <summary>While a proof flies: its rehearsals as they land. Otherwise the report, when the draft has a proof to report.</summary>
        DeskProofPanel Proof(DraftReadout readout)
        {
            IDeskProving proving = _desk.Proving;
            if (proving.Status == DeskProofStatus.Running)
            {
                return Rehearsals(proving);
            }

            if (readout == null)
            {
                return null;
            }

            var report = new List<DeskFact>();
            bool refused = false;
            foreach (PerformanceRow row in readout.Performance)
            {
                DeskTone tone = row.Basis == PerformanceBasis.Refused ? DeskTone.Bad
                    : row.Basis != PerformanceBasis.Proven ? DeskTone.Plain
                    : row.Verdict.Kind == ProofVerdictKind.JustShort ? DeskTone.Caution : DeskTone.Good;
                refused |= row.Basis == PerformanceBasis.Refused;
                report.Add(new DeskFact(string.Empty, DeskText.ReportLine(F, row), string.Empty, tone));
                string reserve = DeskText.ReportReserve(F, row);
                if (reserve.Length > 0)
                {
                    report.Add(new DeskFact(string.Empty, reserve, string.Empty, DeskTone.Plain));
                }
            }

            // A draft nobody has proven has nothing to report: its numbers are the estimate's, and the table says so.
            bool any = false;
            foreach (PerformanceRow row in readout.Performance)
            {
                any |= row.Basis == PerformanceBasis.Proven || row.Basis == PerformanceBasis.Refused;
            }

            return !any ? null : new DeskProofPanel(refused ? DeskText.ReportTitleRefused : DeskText.ReportTitleProven, Array.Empty<string>(),
                Array.Empty<DeskRehearsalRow>(), string.Empty, report, refused ? DeskTone.Bad : DeskTone.Good);
        }

        DeskProofPanel Rehearsals(IDeskProving proving)
        {
            var legs = new List<string>();
            var rows = new List<DeskRehearsalRow>();
            string progress = DeskText.WaitingForFirstRehearsal, destination = string.Empty;
            for (int i = 0; i < proving.Legs.Count; i++)
            {
                DeskProofLeg leg = proving.Legs[i];
                string name = _names.Destination(leg.DestinationId);
                if (i < proving.Legs.Count - 1)
                {
                    legs.Add(DeskText.LegFlown(F, name, leg.Rehearsals.Count));
                    continue;
                }

                destination = name;
                progress = DeskText.LegProgress(F, name, leg.Latest);
                int from = Math.Max(0, leg.Rehearsals.Count - RehearsalRows);
                if (from > 0)
                {
                    legs.Add(DeskText.EarlierRehearsals(F, from));
                }

                ProofRehearsal first = leg.Rehearsals.Count > 0 ? leg.Rehearsals[0] : null;
                bool marked = false;
                for (int r = from; r < leg.Rehearsals.Count; r++)
                {
                    ProofRehearsal rehearsal = leg.Rehearsals[r];
                    bool best = !marked && rehearsal.ReachedOrbit && !double.IsNaN(leg.Latest.BestReserveMs) &&
                                Math.Abs(rehearsal.ReserveMs - leg.Latest.BestReserveMs) < 0.5 && Math.Abs(rehearsal.PayloadKg - leg.Latest.BestPayloadKg) < 0.5;
                    marked |= best;
                    rows.Add(new DeskRehearsalRow(DeskText.Rehearsal(F, rehearsal.Index), DeskText.RehearsalSettings(F, rehearsal, first),
                        DeskText.RehearsalOutcome(F, rehearsal) + (best ? DeskText.Best : string.Empty), rehearsal.ReachedOrbit ? DeskTone.Good : DeskTone.Caution, best));
                }
            }

            return new DeskProofPanel(DeskText.ProvingTitle(_desk.DesignName, DraftBlock, destination), legs, rows, progress, Array.Empty<DeskFact>(), DeskTone.Plain);
        }

        DeskActions Actions(DraftReadout readout, bool proving)
        {
            bool canProve = Provable(out bool allProven);
            string build = DeskText.Build(F, _desk.Block + 1, readout?.Change);
            if (proving)
            {
                return new DeskActions(DeskText.StopProving, true, true, DeskText.ProvingHint, build, false, DeskText.Discard, false, DeskText.Back);
            }

            return new DeskActions(allProven ? DeskText.Proven : DeskText.Prove, canProve, false, allProven ? DeskText.ProvenHint : DeskText.ProveHint, build, CanBuild,
                DeskText.Discard, _desk.Changed, DeskText.Back);
        }

        static bool Contains(IReadOnlyList<string> list, string id)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == id)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

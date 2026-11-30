using System.Collections.Generic;
using Spatium.Company.Flight;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.State;
using Spatium.Gameplay.Company.Proving;
using Spatium.UI.Formatting;

namespace Spatium.UI.Company
{
    /// <summary>
    /// The design desk's words (year-one UX §4 and §9; S8 T5), the one table: the sheet's rows, what the draft would carry, the chief
    /// engineer's proposals and warnings in her voice (first person plural, practical, two sentences at most), a rehearsal's row in the
    /// glossary's words, and a proof's verdict worded from its kind and numbers (gate-4 S8 — no sentence comes from the simulation or
    /// the save). Numbers are <see cref="ICompanyFormatter"/>'s.
    /// </summary>
    public static class DeskText
    {
        public const string Booster = "STAGE 1 · BOOSTER", Upper = "STAGE 2 · UPPER STAGE";
        public const string Engine = "Engine", Engines = "Engines", TankLength = "Tank length", Recovery = "Recovery", NoseCover = "Nose cover";
        public const string ThrowAway = "Throw away", BringBackLater = "Bring back · later", CostAFlight = "Cost a flight";
        public const string EngineLines = "ENGINE LINES";
        public const string OneEngine = "One engine on everything: cheaper units, one point of failure.";
        public const string Destination = "DESTINATION", Payload = "PAYLOAD", Change = "CHANGE", Spare = "SPEED TO SPARE", PerKg = "PRICE PER KG";
        public const string Jobs = "OPEN JOBS ON THIS DESIGN", Target = "TARGET";
        public const string RefitLabel = "Refit", LiftoffLabel = "Lift-off thrust-to-weight", UpperStageLabel = "Upper stage thrust-to-weight";
        public const string FirstTimeLabel = "First time on this design";
        public const string WaitingForFirstRehearsal = "Waiting for the first rehearsal to land…";
        public const string Provisional = "est.";
        public const string Working = "…";
        public const string Back = "Board  B", Discard = "Discard draft", Prove = "Prove  Enter", Proven = "Proven", StopProving = "Stop proving  Esc";
        public const string ProveHint = "Prove flies this design in the simulation until it finds its best climb — about a minute. Nothing is built.";
        public const string ProvingHint = "The rehearsals fly on if you go back to the Board (B). The result arrives there too.";
        public const string ProvenHint = "Proven in the simulation. Its first real flight to each orbit still waits for your go.";
        public const string EngineerAtWork = "Working through the sheets we could build…";
        public const string NoTarget = "No job is open: nothing to design for.";
        public const string NothingNew = "nothing new: only flown parts";
        public const string LiftoffGloss = "how hard it pushes against its own weight; 1.2 and up leaves the pad briskly";
        public const string SilhouetteScale = "Drawn to scale. A tick every 10 m.";

        public static string Title(string design, int block) => design + " · Block " + block.ToString(System.Globalization.CultureInfo.InvariantCulture);

        public static string DraftOf(int builtBlock) => "draft · from Block " + builtBlock.ToString(System.Globalization.CultureInfo.InvariantCulture);

        public const string AsBuilt = "as built · change the sheet to draft the next block";

        // ---- The sheet -------------------------------------------------------------------------------------------------------------

        /// <summary>An engine's chip: its name, and where its line stands when it is not yet usable.</summary>
        public static string EngineChip(ICompanyFormatter f, EngineLineView engine) =>
            engine.Qualified ? engine.Name
            : engine.Qualifying ? engine.Name + " · qualified from " + f.Date(engine.QualifiedFromDay)
            : engine.Name + " · not qualified";

        /// <summary>What qualifying costs and how long it takes (the chip's note, the Qualify button's line).</summary>
        public static string QualifyNote(ICompanyFormatter f, EngineLineView engine) =>
            engine.Qualifying
                ? engine.Name + " is being qualified: it can go on a rocket from " + f.Date(engine.QualifiedFromDay) + "."
                : "Qualify " + engine.Name + " first — " + f.Money(engine.QualificationCostM) + ", ready in " + f.Months(engine.QualificationMonths) + ".";

        public static string QualifyButton(EngineLineView engine) => "Qualify " + engine.Name;

        public static string EngineLine(ICompanyFormatter f, EngineLineView engine) =>
            !engine.Qualified
                ? engine.Name + " · " + (engine.Qualifying ? "qualified from " + f.Date(engine.QualifiedFromDay) : "not qualified")
                : engine.Name + " · " + f.Count(engine.UnitsBuilt) + " built · next unit " + f.Money(engine.NextUnitCostM) + " · " +
                  (engine.Failures == 1 ? "1 failure" : f.Count(engine.Failures) + " failures") +
                  (engine.GroundedThroughDay >= 0 ? " · grounded until " + f.Date(engine.GroundedThroughDay) : string.Empty);

        public static string Grounding(string engineName) =>
            "If a " + engineName + " fails, every rocket with a " + engineName + " is grounded until the cause is found.";

        // ---- What it carries ---------------------------------------------------------------------------------------------------------

        public static string PerformanceTitle(int block, bool draft) =>
            "WHAT BLOCK " + block.ToString(System.Globalization.CultureInfo.InvariantCulture) + (draft ? " WOULD CARRY" : " CARRIES");

        /// <summary>A payload with what it rests on: <c>13.3 t est.</c>, <c>12.9 t proven</c>, <c>cannot fly</c>.</summary>
        public static string PayloadWithBasis(ICompanyFormatter f, double payloadKg, PerformanceBasis basis)
        {
            switch (basis)
            {
                case PerformanceBasis.Proven: return f.Tonnes(payloadKg) + " proven";
                case PerformanceBasis.Refused: return "cannot fly";
                default: return f.Tonnes(payloadKg) + " " + Provisional;
            }
        }

        /// <summary>What the load the block as built carries leaves on the draft: <c>420 m/s</c>, <c>475 m/s short</c>; a dash when nothing changed.</summary>
        public static string SpareAtBuiltLoad(ICompanyFormatter f, PerformanceRow row, bool changed) =>
            !HasSpareAtBuiltLoad(row, changed) ? "—" : f.Speed(row.SpeedToSpareAtPreviousMs) + (row.SpeedToSpareAtPreviousMs < 0 ? " short" : string.Empty);

        /// <summary>The load that speed is with: <c>with 11.5 t</c>; empty when nothing changed.</summary>
        public static string SpareLoad(ICompanyFormatter f, PerformanceRow row, bool changed) =>
            HasSpareAtBuiltLoad(row, changed) ? "with " + f.Tonnes(row.PreviousPayloadKg) : string.Empty;

        static bool HasSpareAtBuiltLoad(PerformanceRow row, bool changed) =>
            changed && row.PreviousPayloadKg > 0 && !double.IsInfinity(row.SpeedToSpareAtPreviousMs) && !double.IsNaN(row.SpeedToSpareAtPreviousMs);

        /// <summary>The block-as-built's value beside a changed one (the mock-up strikes it through; UI Toolkit has no strike-through, so it says so).</summary>
        public static string Was(string value) => "was " + value;

        public static string Footnote(int builtBlock) =>
            "\"was\": Block " + builtBlock.ToString(System.Globalization.CultureInfo.InvariantCulture) + " as built. " + Provisional +
            " is the hall's instant estimate, provisional until you Prove. High orbit is not flown in this prototype: it stays an estimate.";

        public static string Refit(ICompanyFormatter f, DesignChangeCost change) =>
            change.CostM <= 0 ? "nothing changed"
            : f.Money(change.CostM) + " · ready in " + f.Weeks(change.RefitWeeks) + " · rockets on the floor are refitted";

        public static string LiftoffTone(double thrustToWeight, double floor) =>
            thrustToWeight < 1 ? " · cannot leave the pad" : thrustToWeight < floor ? " · too heavy to climb well" : string.Empty;

        public static string UpperStageNote(double thrustToWeight) => thrustToWeight < 1 ? " at ignition · less thrust than weight" : " at ignition";

        public static string FirstTime(IReadOnlyList<FlightRisk> items)
        {
            if (items == null || items.Count == 0)
            {
                return NothingNew;
            }

            var labels = new List<string>(items.Count);
            foreach (FlightRisk item in items)
            {
                labels.Add(item.Label);
            }

            return string.Join(" · ", labels);
        }

        /// <summary>A job on the draft: its load, where to, and — when the draft changes how it stands — how it stood.</summary>
        public static string JobLine(ICompanyFormatter f, DraftJobFit job, string destinationName) =>
            job.Title + " · " + f.Tonnes(job.PayloadKg) + " to " + destinationName.ToLowerInvariant() + (job.Status == JobStatus.Signed ? " · signed" : string.Empty);

        public static string JobFit(ICompanyFormatter f, DraftJobFit job, int builtBlock, bool changed) =>
            BoardText.Fit(f, job.Fit) + (changed && job.Fit.State != job.CurrentFit.State
                ? " · Block " + builtBlock.ToString(System.Globalization.CultureInfo.InvariantCulture) + ": " + FitWord(job.CurrentFit.State)
                : string.Empty);

        /// <summary>The one table from a fit state to its word.</summary>
        public static string FitWord(FitState state)
        {
            switch (state)
            {
                case FitState.Fits: return "fits";
                case FitState.Marginal: return "marginal";
                case FitState.WillNotFit: return "cannot carry";
                default: return "cannot reach";
            }
        }

        // ---- The chief engineer ------------------------------------------------------------------------------------------------------

        public static string EngineerHeading(string name) => "CHIEF ENGINEER · " + name.ToUpperInvariant();

        public static string For(ICompanyFormatter f, string jobTitle, double payloadKg, string destinationName) =>
            "For: " + jobTitle + ", " + f.Tonnes(payloadKg) + " to " + destinationName.ToLowerInvariant();

        /// <summary>The one table from a proposal's tag to its heading.</summary>
        public static string Tag(ProposalTag tag)
        {
            switch (tag)
            {
                case ProposalTag.Cheap: return "CHEAP";
                case ProposalTag.Capable: return "CAPABLE";
                default: return "RELIABLE";
            }
        }

        public const string OnTheDesk = " · ON THE DESK";

        public static string ARocket(ICompanyFormatter f, double costM) => f.Money(costM) + " a rocket";

        /// <summary>A proposal in the engineer's voice: the change in words, then what it buys or costs. Two sentences.</summary>
        public static string Quote(ICompanyFormatter f, DesignProposal proposal, DeskWords words)
        {
            if (!proposal.Found)
            {
                return "\"Nothing we can build does this with margin. We would need a better engine or a lighter load.\"";
            }

            string change = Changes(f, words.Built, proposal.Sheet, words);
            string buys;
            string spare = words.TargetTitle + " goes with " + f.Speed(proposal.Estimate.SpeedToSpareMs) + " to spare";
            int firsts = proposal.FirstTimeItems.Count;
            switch (proposal.Tag)
            {
                case ProposalTag.Cheap:
                    buys = spare + (firsts == 0 ? ", and the factory builds nothing new." : ", for the least money a flight.");
                    break;
                case ProposalTag.Capable:
                    buys = !double.IsNaN(proposal.NextValue) && proposal.NextDestinationId != words.TargetDestinationId
                        ? spare + ", and it would take " + f.Tonnes(proposal.NextValue) + " to " + words.Destination(proposal.NextDestinationId).ToLowerInvariant() +
                          (firsts > 0 ? " — but " + Things(f, firsts) + " on it " + (firsts == 1 ? "has" : "have") + " never flown." : ".")
                        : spare + ", the most we can get from these parts" + (firsts > 0 ? " — with " + Things(f, firsts) + " that " + (firsts == 1 ? "has" : "have") + " never flown." : ".");
                    break;
                default:
                    buys = spare + (firsts == 0 ? ", and nothing on it is new." : ", with only " + Things(f, firsts) + " new to go wrong.");
                    break;
            }

            if (proposal.NeedsQualification.Count > 0)
            {
                var names = new List<string>();
                foreach (string id in proposal.NeedsQualification)
                {
                    names.Add(words.Engine(id));
                }

                // Two sentences at most: what waits on a qualification says that, and leaves the rest to the sheet's own first-time line.
                int aside = buys.IndexOf(" — ", System.StringComparison.Ordinal);
                buys = (aside >= 0 ? buys.Substring(0, aside) : buys.TrimEnd('.')) + ", once " + string.Join(" and ", names) + (names.Count == 1 ? " is" : " are") + " qualified.";
            }

            return "\"" + change + " " + buys + "\"";
        }

        static string Things(ICompanyFormatter f, int count) => count == 1 ? "one thing" : f.Count(count) + " things";

        /// <summary>What differs between two sheets, as an instruction: "Stretch the booster to 48 m and put a Vela on the upper stage."</summary>
        public static string Changes(ICompanyFormatter f, DesignSheet from, DesignSheet to, DeskWords words)
        {
            var parts = new List<string>();
            StageChanges(f, from.Booster, to.Booster, 0, "booster", words, parts);
            StageChanges(f, from.Upper, to.Upper, 1, "upper stage", words, parts);
            if (from.FairingId != to.FairingId)
            {
                parts.Add("fit the " + words.Fairing(to.FairingId).ToLowerInvariant() + " nose cover");
            }

            if (parts.Count == 0)
            {
                return "Keep the rocket as it is.";
            }

            string text = parts.Count == 1 ? parts[0] : string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[parts.Count - 1];
            return char.ToUpperInvariant(text[0]) + text.Substring(1) + ".";
        }

        static void StageChanges(ICompanyFormatter f, StageDesign from, StageDesign to, int stage, string name, DeskWords words, List<string> parts)
        {
            if (from.TankSteps != to.TankSteps)
            {
                parts.Add((to.TankSteps > from.TankSteps ? "stretch the " : "shorten the ") + name + " tank to " + f.Metres(words.TankLength(stage, to.TankSteps)));
            }

            if (from.EngineId != to.EngineId)
            {
                parts.Add("put " + (to.EngineCount == 1 ? "a " + words.Engine(to.EngineId) : f.Count(to.EngineCount) + " " + words.Engine(to.EngineId) + " engines") +
                          " on the " + name);
            }
            else if (from.EngineCount != to.EngineCount)
            {
                parts.Add("fly " + f.Count(to.EngineCount) + " " + words.Engine(to.EngineId) + " engines on the " + name);
            }
        }

        /// <summary>The engineer's plain warning for a draft that cannot be built (the rules' reason, in her mouth).</summary>
        public static string CannotBuild(string reason) => "\"" + reason + "\"";

        /// <summary>For a draft that would not leave the pad or not climb.</summary>
        public static string CannotLiftOff(ICompanyFormatter f, double thrustToWeight, double floor) =>
            thrustToWeight < 1
                ? "\"It cannot leave the pad: thrust-to-weight " + f.Ratio(thrustToWeight) + " at lift-off. More engines, or shorter tanks.\""
                : "\"Too heavy to climb well: thrust-to-weight " + f.Ratio(thrustToWeight) + " at lift-off, and we fly nothing under " + f.Ratio(floor) +
                  ". More engines, or shorter tanks.\"";

        /// <summary>For an upper stage that lights with less thrust than its weight.</summary>
        public static string WeakUpperStage(ICompanyFormatter f, double thrustToWeight) =>
            "\"The upper stage is weak: thrust-to-weight " + f.Ratio(thrustToWeight) +
            " at ignition, so it loses speed holding itself up. A shorter tank or a stronger engine would carry more.\"";

        public static string CarriesNothing(string destinationName) =>
            "\"As drawn it carries nothing to " + destinationName.ToLowerInvariant() + ". It needs more push or less rocket.\"";

        // ---- Prove ---------------------------------------------------------------------------------------------------------------------

        public static string ProvingTitle(string design, int block, string destinationName) =>
            "PROVING " + design.ToUpperInvariant() + " · BLOCK " + block.ToString(System.Globalization.CultureInfo.InvariantCulture) +
            (string.IsNullOrEmpty(destinationName) ? " — waiting for the simulation" : " — " + destinationName.ToLowerInvariant());

        public static string Rehearsal(ICompanyFormatter f, int index) => "Rehearsal " + f.Count(index);

        /// <summary>
        /// What a rehearsal tried, against the first of its proof, in the glossary's words: when it turned downrange, how steep its first
        /// minute was, how hard it pushed through max-q — or the load aboard, once the proof tries other payloads.
        /// </summary>
        public static string RehearsalSettings(ICompanyFormatter f, ProofRehearsal rehearsal, ProofRehearsal first)
        {
            if (ReferenceEquals(rehearsal, first))
            {
                return "the first climb · " + f.Tonnes(rehearsal.PayloadKg) + " aboard";
            }

            if (System.Math.Abs(rehearsal.PayloadKg - first.PayloadKg) > 1)
            {
                return (rehearsal.PayloadKg > first.PayloadKg ? "a heavier load · " : "a lighter load · ") + f.Tonnes(rehearsal.PayloadKg) + " aboard";
            }

            var parts = new List<string>(3);
            if (rehearsal.PitchOverSpeedMs < first.PitchOverSpeedMs - 0.01) parts.Add("turning downrange earlier");
            else if (rehearsal.PitchOverSpeedMs > first.PitchOverSpeedMs + 0.01) parts.Add("turning downrange later");
            if (rehearsal.PitchKickRad < first.PitchKickRad - 1e-5) parts.Add("steeper first minute");
            else if (rehearsal.PitchKickRad > first.PitchKickRad + 1e-5) parts.Add("flatter first minute");
            if (rehearsal.MaxDynamicPressurePa < first.MaxDynamicPressurePa - 1) parts.Add("gentler through max-q");
            else if (rehearsal.MaxDynamicPressurePa > first.MaxDynamicPressurePa + 1) parts.Add("harder through max-q");
            // Two at most: the row is one line, and the outcome beside it matters more.
            return parts.Count == 0 ? "the same climb again" : parts.Count == 1 ? parts[0] : parts[0] + " · " + parts[1];
        }

        /// <summary>How a rehearsal ended: reached orbit with speed to spare, or where it stopped and by how much it was short.</summary>
        public static string RehearsalOutcome(ICompanyFormatter f, ProofRehearsal rehearsal)
        {
            if (rehearsal.ReachedOrbit)
            {
                return "✓ reached orbit · " + f.Speed(rehearsal.ReserveMs) + " to spare";
            }

            if (rehearsal.ShortByMs > 0)
            {
                return "✕ fell short by " + f.Speed(rehearsal.ShortByMs);
            }

            // The one table from the furthest beat reached to how a flight that did not get to the question of speed ended.
            switch (rehearsal.BeatReached)
            {
                case FlightBeat.Liftoff: return "✕ never left the pad";
                case FlightBeat.MaxQ: return "✕ broke up at max-q";
                case FlightBeat.Staging: return "✕ lost its way after staging";
                default: return "✕ fell short on the upper stage";
            }
        }

        public const string Best = "  ← best";

        public static string LegProgress(ICompanyFormatter f, string destinationName, ProofActivity activity) =>
            destinationName + ": " + BoardText.ProvingProgress(f, activity);

        public static string LegFlown(ICompanyFormatter f, string destinationName, int rehearsals) =>
            destinationName + ": flown · " + f.Count(rehearsals) + " rehearsals";

        public static string EarlierRehearsals(ICompanyFormatter f, int hidden) => "… " + f.Count(hidden) + " earlier rehearsals";

        public const string ProofCancelled = "Proving stopped. The draft stays on the desk, unproven.";
        public const string ProofFailed = "The simulation could not fly this proof. The draft stays an estimate.";
        public const string ReportTitleProven = "PROVEN IN THE SIMULATION";
        public const string ReportTitleRefused = "THE PROOF FOUND A PROBLEM";

        /// <summary>A destination's line of the proof report, in the engineer's words.</summary>
        public static string ReportLine(ICompanyFormatter f, PerformanceRow row)
        {
            string name = row.DestinationName;
            switch (row.Basis)
            {
                case PerformanceBasis.Proven:
                    string found = name + ": " + f.Tonnes(row.PayloadKg) + " proven. The hall estimated " + f.Tonnes(row.EstimatePayloadKg) + "; the flight found " +
                                   f.Tonnes(row.PayloadKg) + ".";
                    return row.Verdict.Kind == ProofVerdictKind.JustShort ? found + " " + Verdict(f, row.Verdict, row.PayloadKg, row.DesignPayloadKg) : found;
                case PerformanceBasis.Refused:
                    return name + ": this design cannot fly there. " + Verdict(f, row.Verdict, row.PayloadKg, row.DesignPayloadKg);
                case PerformanceBasis.EstimateOnly:
                    return name + ": " + f.Tonnes(row.PayloadKg) + " " + Provisional + " — not flown in this prototype.";
                default:
                    return name + ": " + f.Tonnes(row.PayloadKg) + " " + Provisional + " — its proof is still to come.";
            }
        }

        /// <summary>The reserve the proof's first climb left, at the load its vehicle was drawn for; empty for a design that did not get there.</summary>
        public static string ReportReserve(ICompanyFormatter f, PerformanceRow row) =>
            row.Basis != PerformanceBasis.Proven || row.ReserveMs < 0 ? string.Empty
                : "With " + f.Tonnes(row.DesignPayloadKg) + " aboard it reached orbit with " + f.Speed(row.ReserveMs) + " to spare — a fuel reserve of " +
                  f.Percent(row.ReserveFraction) + " of the upper stage's.";

        /// <summary>
        /// A proof's verdict in plain words, from its kind and numbers — the one table (gate-4 S8). A record from a save made before
        /// verdicts had kinds says what it said then.
        /// </summary>
        public static string Verdict(ICompanyFormatter f, ProofVerdict verdict, double payloadKg, double designPayloadKg)
        {
            switch (verdict.Kind)
            {
                case ProofVerdictKind.Flies:
                    return "It flies: it carries " + f.Tonnes(payloadKg) + ".";
                case ProofVerdictKind.JustShort:
                    return "Just short: it carries " + f.Tonnes(payloadKg) + ", not the " + f.Tonnes(designPayloadKg) + " we drew it for" +
                           (verdict.ShortByMs > 0 ? " (" + f.Speed(verdict.ShortByMs) + " short with that aboard)." : ".");
                case ProofVerdictKind.UpperStageTooWeak:
                    return "The upper stage is too weak to lift itself (thrust-to-weight " + f.Ratio(verdict.ThrustToWeight) +
                           " at ignition). Shorten its tank or give it a stronger engine.";
                case ProofVerdictKind.NotEnoughSpeed:
                    return verdict.ShortByMs > 0 ? "Not enough speed: its best climb fell " + f.Speed(verdict.ShortByMs) + " short of orbit."
                        : "Not enough speed: no climb reached orbit.";
                case ProofVerdictKind.DoesNotLiftOff:
                    return "It does not leave the pad (thrust-to-weight " + f.Ratio(verdict.ThrustToWeight) + " at lift-off).";
                case ProofVerdictKind.BreaksUp:
                    return "Every climb broke it up in the thick air.";
                case ProofVerdictKind.GuidanceFails:
                    return "Its guidance found no way to that orbit.";
                case ProofVerdictKind.OrbitNotReachable:
                    return "That orbit cannot be flown from our site directly.";
                case ProofVerdictKind.CannotBeBuilt:
                    return "The parts cannot build it: " + verdict.Detail + ".";
                default:
                    return string.IsNullOrEmpty(verdict.Detail) ? string.Empty : char.ToUpperInvariant(verdict.Detail[0]) + verdict.Detail.Substring(1) + ".";
            }
        }

        // ---- Build ---------------------------------------------------------------------------------------------------------------------

        public static string Build(ICompanyFormatter f, int block, DesignChangeCost change) =>
            "Build Block " + block.ToString(System.Globalization.CultureInfo.InvariantCulture) +
            (change != null && change.CostM > 0 ? " — " + f.Money(change.CostM) + " · ready in " + f.Weeks(change.RefitWeeks) : string.Empty);

        public static string Ordered(string design, int block) =>
            design + " Block " + block.ToString(System.Globalization.CultureInfo.InvariantCulture) + " ordered. Its first flight to each orbit waits for your go.";
    }

    /// <summary>The names and lengths the desk's sentences need, looked up for one draft (the presenter fills it; the text table only reads).</summary>
    public sealed class DeskWords
    {
        readonly BoardNames _names;
        readonly SheetOptions _options;

        public DeskWords(BoardNames names, SheetOptions options, DesignSheet built, string targetTitle, string targetDestinationId)
        {
            _names = names;
            _options = options;
            Built = built;
            TargetTitle = targetTitle;
            TargetDestinationId = targetDestinationId;
        }

        public DesignSheet Built { get; }
        public string TargetTitle { get; }
        public string TargetDestinationId { get; }

        public string Engine(string id) => _names.Engine(id);

        public string Fairing(string id) => _names.Fairing(id);

        public string Destination(string id) => _names.Destination(id);

        /// <summary>The length of a stage's tank step, m (0 = the booster); 0 for a step outside the sheet's range.</summary>
        public double TankLength(int stage, int steps)
        {
            IReadOnlyList<double> lengths = _options == null ? null : (stage == 0 ? _options.Booster : _options.Upper).TankLengthsM;
            return lengths != null && steps >= 1 && steps <= lengths.Count ? lengths[steps - 1] : 0;
        }
    }
}

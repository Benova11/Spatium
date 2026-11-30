using System;
using System.Collections.Generic;
using Spatium.Company.Flight;
using Spatium.Company.Rules;
using Spatium.Company.State;

namespace Spatium.Company.Commands
{
    /// <summary>Who a command comes from.</summary>
    public enum CommandSource
    {
        Player = 0,

        /// <summary>The flight side reporting a result (a finished proof): part of the command log, not a decision of the player's.</summary>
        FlightSide = 1,

        /// <summary>
        /// The app's own bookkeeping (a design's proofs asked again on new flight-side data, a draft's request taken back, a flight
        /// watched, its orbital records filed): in the command log, so the year replays with it — not a decision of the player's, so
        /// it is not in the decision log and Undo never takes it back in a decision's place (gate-4 A-S2).
        /// </summary>
        App = 2,
    }

    /// <summary>
    /// A player action as data. Applied only through <see cref="ICompanyCommandProcessor"/>; a list of them from a seed replays a
    /// game exactly (undo is replay). Each command delegates to one rule; none holds logic of its own.
    /// </summary>
    public interface ICompanyCommand
    {
        /// <summary>Who issued it: the player's are decisions and go in the decision log; the flight side's (a proof coming in) are not.</summary>
        CommandSource Source { get; }

        /// <summary>A short kind for the decision log and telemetry ("sign", "build", "go").</summary>
        string Kind { get; }

        /// <summary>The decision in words, for the log.</summary>
        string Describe();

        RuleResult Execute(CompanyState state, ICompanyRules rules);
    }

    public sealed class SignJob : ICompanyCommand
    {
        public SignJob(string jobId) => JobId = jobId;
        public string JobId { get; }
        public string Kind => "sign";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => "Sign " + JobId;
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Jobs.Sign(s, JobId);
    }

    /// <summary>Pass on an open job (it stays on the market for the rival): a decision like any other, so the log replays it and Undo takes it back.</summary>
    public sealed class DeclineJob : ICompanyCommand
    {
        public DeclineJob(string jobId) => JobId = jobId;
        public string JobId { get; }
        public string Kind => "decline";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => "Decline " + JobId;
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Jobs.Decline(s, JobId);
    }

    /// <summary>Build a new block of a design from a sheet.</summary>
    public sealed class CommitDesignBlock : ICompanyCommand
    {
        public CommitDesignBlock(string designId, DesignSheet sheet)
        {
            DesignId = designId;
            Sheet = sheet?.Copy();
        }

        public string DesignId { get; }
        public DesignSheet Sheet { get; }
        public string Kind => "build";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => "Build a new block of " + DesignId;
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Engineering.Designs.CommitBlock(s, DesignId, Sheet);
    }

    public sealed class AddDesignVariant : ICompanyCommand
    {
        public AddDesignVariant(DesignSheet sheet, string name)
        {
            Sheet = sheet?.Copy();
            Name = name;
        }

        public DesignSheet Sheet { get; }
        public string Name { get; }
        public string Kind => "variant";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => "Tool a variant " + Name;
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Engineering.Designs.AddVariant(s, Sheet, Name);
    }

    /// <summary>
    /// Ask for the proofs of a sheet drawn from a design (the desk's Prove, before anything is built): one provisional record per
    /// destination, holding the instant estimate. Building a block or tooling a variant asks for its own.
    /// </summary>
    public sealed class RequestProof : ICompanyCommand
    {
        public RequestProof(string designId, DesignSheet sheet)
        {
            DesignId = designId;
            Sheet = sheet?.Copy();
        }

        public string DesignId { get; }
        public DesignSheet Sheet { get; }
        public string Kind => "prove";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => "Prove a sheet of " + DesignId;
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Engineering.Proofs.Request(s, DesignId, Sheet);
    }

    /// <summary>Take back the request for a draft's proofs (the desk's Cancel while they fly): the records still awaited are dropped.</summary>
    public sealed class WithdrawProof : ICompanyCommand
    {
        public WithdrawProof(string designId, DesignSheet sheet)
        {
            DesignId = designId;
            Sheet = sheet?.Copy();
        }

        public string DesignId { get; }
        public DesignSheet Sheet { get; }
        public string Kind => "prove-cancel";

        // Not a decision: undoing it would bring a proof the player stopped back (gate-4 A-S2). Undo takes back the Prove it answers.
        public CommandSource Source => CommandSource.App;
        public string Describe() => "Stop proving a sheet of " + DesignId;
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Engineering.Proofs.Withdraw(s, DesignId, Sheet);
    }

    /// <summary>
    /// A design's proofs asked again for the block as built (its records are stale: the flight side's data changed, or a save from
    /// another build's parts). The proof service's own request — nobody decided it.
    /// </summary>
    public sealed class RenewProofs : ICompanyCommand
    {
        public RenewProofs(string designId) => DesignId = designId;
        public string DesignId { get; }
        public string Kind => "prove-again";
        public CommandSource Source => CommandSource.App;
        public string Describe() => "Prove " + DesignId + " again";

        public RuleResult Execute(CompanyState s, ICompanyRules r) =>
            s.HasDesign(DesignId) ? r.Engineering.Proofs.Request(s, DesignId, s.Design(DesignId).Sheet) : RuleResult.Refused("No rocket.");
    }

    /// <summary>
    /// A finished proof, carried in as data: the company never flies anything itself, so the same command log replays to the same state.
    /// Issued by the proof service when the simulation's Prove (or the stand-in) has answered.
    /// </summary>
    public sealed class AcceptProof : ICompanyCommand
    {
        public AcceptProof(ProofReport report) => Report = report;
        public ProofReport Report { get; }
        public string Kind => "proof";
        public CommandSource Source => CommandSource.FlightSide;
        public string Describe() => "Proof in: " + (Report?.Fingerprint ?? string.Empty);
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Engineering.Proofs.Accept(s, Report);
    }

    public sealed class QualifyEngine : ICompanyCommand
    {
        public QualifyEngine(string engineId) => EngineId = engineId;
        public string EngineId { get; }
        public string Kind => "qualify";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => "Qualify " + EngineId;
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Engineering.Engines.Qualify(s, EngineId);
    }

    /// <summary>Put a flight on the Manifest: a design to a destination with signed jobs and/or spare-room use. With no jobs on a proven route, this is "fly the route again".</summary>
    public sealed class PlanFlight : ICompanyCommand
    {
        public PlanFlight(string designId, string destinationId, IReadOnlyList<string> jobIds, SpareRoomUse spareRoom)
        {
            DesignId = designId;
            DestinationId = destinationId;
            JobIds = jobIds ?? Array.Empty<string>();
            SpareRoom = spareRoom;
        }

        public string DesignId { get; }
        public string DestinationId { get; }
        public IReadOnlyList<string> JobIds { get; }
        public SpareRoomUse SpareRoom { get; }
        public string Kind => "plan";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => "Plan " + DesignId + " to " + DestinationId + (JobIds.Count > 0 ? " with " + string.Join(", ", JobIds) : "") + " (" + SpareRoom + ")";
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Operations.Manifest.Plan(s, DesignId, DestinationId, JobIds, SpareRoom);
    }

    /// <summary>The company's name, as the founder typed it on the pad at dawn (UX §1.2). An empty name is refused.</summary>
    public sealed class NameCompany : ICompanyCommand
    {
        public NameCompany(string name) => Name = (name ?? string.Empty).Trim();
        public string Name { get; }
        public string Kind => "name";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => "Name the company " + Name;

        public RuleResult Execute(CompanyState s, ICompanyRules r)
        {
            if (Name.Length == 0)
                return RuleResult.Refused("A company needs a name.");
            s.Identity.Name = Name;
            return RuleResult.Done;
        }
    }

    /// <summary>The go for a flight on the Manifest: it flies now.</summary>
    public sealed class GoForLaunch : ICompanyCommand
    {
        public GoForLaunch(string entryId) => EntryId = entryId;
        public string EntryId { get; }
        public string Kind => "go";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => "Go for launch " + EntryId;
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Operations.Launches.Go(s, EntryId);
    }

    /// <summary>
    /// A flight of the company's was watched, or skipped to its result — the same thing to the company (S8 T6; gate-4 B-3). The
    /// opening flight is offered on the pad until this is in the year; nothing else reads it.
    /// </summary>
    public sealed class MarkFlightWatched : ICompanyCommand
    {
        public MarkFlightWatched(int number) => Number = number;
        public int Number { get; }
        public string Kind => "watched";
        public CommandSource Source => CommandSource.App;
        public string Describe() => "Flight " + Number + " watched";

        public RuleResult Execute(CompanyState s, ICompanyRules r)
        {
            var flight = s.FlightOrNull(Number);
            if (flight == null)
                return RuleResult.Refused("No such flight.");
            if (flight.Watched)
                return RuleResult.Refused("That flight was watched already.");
            flight.Watched = true;
            return RuleResult.Done;
        }
    }

    /// <summary>
    /// What a flight left in orbit has been settled with the orbital registry — written, or found to be nothing (gate-4 B-3). Until
    /// this is in the year the flight's records are still owed, whatever the registry holds and however the session ended.
    /// </summary>
    public sealed class MarkFlightFiled : ICompanyCommand
    {
        public MarkFlightFiled(int number) => Number = number;
        public int Number { get; }
        public string Kind => "filed";
        public CommandSource Source => CommandSource.App;
        public string Describe() => "Flight " + Number + " filed";

        public RuleResult Execute(CompanyState s, ICompanyRules r)
        {
            var flight = s.FlightOrNull(Number);
            if (flight == null)
                return RuleResult.Refused("No such flight.");
            if (flight.Filed)
                return RuleResult.Refused("That flight is filed already.");
            flight.Filed = true;
            return RuleResult.Done;
        }
    }

    public sealed class MoveManifestEntry : ICompanyCommand
    {
        public MoveManifestEntry(string entryId, ManifestMove move)
        {
            EntryId = entryId;
            Move = move;
        }

        public string EntryId { get; }
        public ManifestMove Move { get; }
        public string Kind => "manifest order";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => "Move " + EntryId + " " + Move;
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Operations.Manifest.Move(s, EntryId, Move);
    }

    public sealed class SetManifestHold : ICompanyCommand
    {
        public SetManifestHold(string entryId, ManifestHold hold)
        {
            EntryId = entryId;
            Hold = hold;
        }

        public string EntryId { get; }
        public ManifestHold Hold { get; }
        public string Kind => "hold";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => Hold + " " + EntryId;
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Operations.Manifest.SetHold(s, EntryId, Hold);
    }

    public sealed class SetSpareRoom : ICompanyCommand
    {
        public SetSpareRoom(string entryId, SpareRoomUse spareRoom)
        {
            EntryId = entryId;
            SpareRoom = spareRoom;
        }

        public string EntryId { get; }
        public SpareRoomUse SpareRoom { get; }
        public string Kind => "spare room";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => "Spare room of " + EntryId + ": " + SpareRoom;
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Operations.Manifest.SetSpareRoom(s, EntryId, SpareRoom);
    }

    public sealed class RemoveManifestEntry : ICompanyCommand
    {
        public RemoveManifestEntry(string entryId) => EntryId = entryId;
        public string EntryId { get; }
        public string Kind => "remove flight";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => "Remove " + EntryId;
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Operations.Manifest.Remove(s, EntryId);
    }

    public sealed class WorkOvertime : ICompanyCommand
    {
        public string Kind => "overtime";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => "Overtime";
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Operations.Factory.Overtime(s);
    }

    public sealed class SetShift : ICompanyCommand
    {
        public SetShift(ShiftPattern shift) => Shift = shift;
        public ShiftPattern Shift { get; }
        public string Kind => "shift";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => Shift == ShiftPattern.Double ? "Start the second shift" : "Stop the second shift";
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Operations.Factory.SetShift(s, Shift);
    }

    public sealed class SetUpConstellation : ICompanyCommand
    {
        public SetUpConstellation(string shellId, int target)
        {
            ShellId = shellId;
            Target = target;
        }

        public string ShellId { get; }
        public int Target { get; }
        public string Kind => "band";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => "Plan the band: " + Target + " on " + ShellId;
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Operations.Constellation.SetUp(s, ShellId, Target);
    }

    public sealed class AnswerQuestion : ICompanyCommand
    {
        public AnswerQuestion(string questionId, QuestionAnswer answer)
        {
            QuestionId = questionId;
            Answer = answer;
        }

        public string QuestionId { get; }
        public QuestionAnswer Answer { get; }
        public string Kind => "answer";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => "Answer " + QuestionId + ": " + Answer;
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Questions.Answer(s, QuestionId, Answer);
    }

    public sealed class EndMonth : ICompanyCommand
    {
        public string Kind => "end month";
        public CommandSource Source => CommandSource.Player;
        public string Describe() => "End the month";
        public RuleResult Execute(CompanyState s, ICompanyRules r) => r.Calendar.EndMonth(s);
    }
}

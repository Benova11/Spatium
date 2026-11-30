using System;
using System.Collections.Generic;
using Spatium.Company.Commands;
using Spatium.Company.Definitions;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Gameplay.Company.Session;

namespace Spatium.Gameplay.Company.Desk
{
    /// <summary>A job the desk can be aimed at (the chief engineer designs for it; the performance panel judges the draft against it).</summary>
    public sealed class DeskTarget
    {
        public DeskTarget(string jobId, string title, string destinationId, double payloadKg, string fairingId)
        {
            JobId = jobId;
            Title = title;
            DestinationId = destinationId;
            PayloadKg = payloadKg;
            FairingId = fairingId;
        }

        public string JobId { get; }
        public string Title { get; }
        public string DestinationId { get; }
        public double PayloadKg { get; }
        public string FairingId { get; }
    }

    /// <summary>The desk's read models and where their answers come from, as one dependency.</summary>
    public sealed class DeskSources
    {
        public DeskSources(ScenarioDefinition scenario, ICompanyStateSource state, ICompanyRevision revision, IEngineLinesReader engines, IDeskReadings readings)
        {
            Scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            State = state ?? throw new ArgumentNullException(nameof(state));
            Revision = revision ?? throw new ArgumentNullException(nameof(revision));
            Engines = engines ?? throw new ArgumentNullException(nameof(engines));
            Readings = readings ?? throw new ArgumentNullException(nameof(readings));
        }

        public ScenarioDefinition Scenario { get; }
        public ICompanyStateSource State { get; }
        public ICompanyRevision Revision { get; }
        public IEngineLinesReader Engines { get; }
        public IDeskReadings Readings { get; }
    }

    /// <summary>
    /// The design desk's working state (year-one UX §4; S8 T5): the design on the desk, the draft drawn from it, the job it is aimed at,
    /// and what the read models say of it — read off the frame, so a number may be a moment older than the sheet
    /// (<see cref="ReadingIsCurrent"/>). The draft is the desk's own: nothing in the company changes until a command is issued — Prove
    /// (a request for proofs), Build (a new block), Qualify (an engine line).
    /// </summary>
    public interface IDesignDesk
    {
        /// <summary>Moves when anything a screen shows of the desk did — but a rehearsal landing, which is <see cref="ProofVersion"/>'s.</summary>
        int Version { get; }

        /// <summary>Moves when a rehearsal of the draft's proof landed: only the proof panel's list changed (gate-4 A-S6).</summary>
        int ProofVersion { get; }

        /// <summary>Empty until the desk was first shown.</summary>
        string DesignId { get; }

        string DesignName { get; }

        /// <summary>The block as built (the draft would be the next).</summary>
        int Block { get; }

        DesignSheet Built { get; }
        DesignSheet Draft { get; }

        /// <summary>True when the draft differs from the block as built.</summary>
        bool Changed { get; }

        IReadOnlyList<DeskTarget> Targets { get; }

        /// <summary>Null when no job is open or signed.</summary>
        DeskTarget Target { get; }

        IReadOnlyList<EngineLineView> Engines { get; }

        /// <summary>Null until the first reading is in.</summary>
        SheetOptions Options { get; }

        /// <summary>The newest reading of this design; null before the first.</summary>
        DeskReading Reading { get; }

        /// <summary>True when <see cref="Reading"/> is of the draft as it stands, on the company as it stands, for the target as it stands.</summary>
        bool ReadingIsCurrent { get; }

        /// <summary>The chief engineer's proposals for the target on the company as it stands; null while she is at work.</summary>
        DeskProposals Proposals { get; }

        /// <summary>The proposal the draft is (0–2), or −1.</summary>
        int ProposalOnDesk { get; }

        IDeskProving Proving { get; }

        /// <summary>The screen came up: the first rocket goes on the desk (or stays), and its readings are asked for.</summary>
        void Show();

        /// <summary>A frame with the desk up: follows the company's revision, the readings as they come in and the rehearsals as they land.</summary>
        void Tick();

        void SetEngine(int stage, string engineId);

        void StepEngines(int stage, int by);

        void StepTank(int stage, int by);

        void SetFairing(string fairingId);

        void SetTarget(string jobId);

        /// <summary>Puts a proposal's sheet on the desk.</summary>
        void Apply(int proposal);

        /// <summary>Back to the block as built.</summary>
        void Discard();

        void Prove();

        void CancelProof();

        /// <summary>Builds the draft as the next block (a command); on success the desk holds the new block, unchanged.</summary>
        CommandResult Commit();

        CommandResult Qualify(string engineId);
    }
}

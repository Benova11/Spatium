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
    /// <summary>
    /// The desk (<see cref="IDesignDesk"/>): it keeps the draft, follows the company's revision, asks <see cref="IDeskReadings"/> what the
    /// draft would do and what the chief engineer proposes, and issues the company's commands. It holds no rule of the company's.
    /// </summary>
    public sealed class DesignDesk : IDesignDesk
    {
        readonly DeskSources _sources;
        readonly IDeskProving _proving;
        readonly ICompanyCommands _commands;
        readonly List<DeskTarget> _targets = new List<DeskTarget>();
        IReadOnlyList<EngineLineView> _engines = Array.Empty<EngineLineView>();
        DeskTarget _target;
        bool _targetChosen;
        int _revision = -1, _readings = -1, _provingVersion = -1, _rehearsals = -1;

        public DesignDesk(DeskSources sources, IDeskProving proving, ICompanyCommands commands)
        {
            _sources = sources ?? throw new ArgumentNullException(nameof(sources));
            _proving = proving ?? throw new ArgumentNullException(nameof(proving));
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        }

        public int Version { get; private set; }
        public int ProofVersion { get; private set; }
        public string DesignId { get; private set; } = string.Empty;
        public string DesignName { get; private set; } = string.Empty;
        public int Block { get; private set; }
        public DesignSheet Built { get; private set; }
        public DesignSheet Draft { get; private set; }
        public bool Changed => Draft != null && !Draft.SameAs(Built);
        public IReadOnlyList<DeskTarget> Targets => _targets;
        public DeskTarget Target => _target;
        public IReadOnlyList<EngineLineView> Engines => _engines;
        public SheetOptions Options => _sources.Readings.Options;
        public IDeskProving Proving => _proving;
        public int ProposalOnDesk { get; private set; } = -1;

        public DeskReading Reading
        {
            get
            {
                DeskReading reading = _sources.Readings.Reading;
                return reading != null && reading.DesignId == DesignId ? reading : null;
            }
        }

        public bool ReadingIsCurrent
        {
            get
            {
                DeskReading reading = Reading;
                return reading != null && Draft != null && reading.Sheet.SameAs(Draft) && reading.Revision == _sources.Revision.Revision &&
                       reading.TargetJobId == TargetId;
            }
        }

        public DeskProposals Proposals
        {
            get
            {
                DeskProposals proposals = _sources.Readings.Proposals;
                return proposals != null && proposals.Key == _proposalsFor ? proposals : null;
            }
        }

        string TargetId => _target != null ? _target.JobId : string.Empty;

        public void Show()
        {
            _revision = -1;
            Follow();
        }

        public void Tick()
        {
            _proving.Tick();
            if (_sources.Revision.Revision != _revision)
            {
                Follow();
            }

            if (_sources.Readings.Version != _readings)
            {
                _readings = _sources.Readings.Version;
                AimOnce();
                MarkProposal();
                Version++;
            }

            if (_proving.Version != _provingVersion)
            {
                _provingVersion = _proving.Version;
                Version++;
            }

            if (_proving.RehearsalVersion != _rehearsals)
            {
                _rehearsals = _proving.RehearsalVersion;
                ProofVersion++;
            }
        }

        /// <summary>The company moved (or the desk came up): the design, the jobs and the engine lines are read again, the draft kept when it still stands.</summary>
        void Follow()
        {
            _revision = _sources.Revision.Revision;
            CompanyState state = _sources.State.Current;
            DesignState design = null;
            foreach (DesignState known in state.Designs)
            {
                if (known.Id == DesignId)
                {
                    design = known;
                }
            }

            if (design == null && state.Designs.Count > 0)
            {
                design = state.Designs[0];
                Draft = null;
            }

            if (design == null)
            {
                return;
            }

            // A new block was built (here, or by an undo): the draft drawn from the old one is gone with it.
            if (Draft == null || design.Block != Block || !design.Sheet.SameAs(Built))
            {
                Draft = design.Sheet.Copy();
            }

            DesignId = design.Id;
            DesignName = design.Name;
            Block = design.Block;
            Built = design.Sheet.Copy();
            _engines = _sources.Engines.Lines();

            _targets.Clear();
            foreach (JobState job in state.Jobs)
            {
                if (job.Status == JobStatus.Open || job.Status == JobStatus.Signed)
                {
                    JobDefinition def = _sources.Scenario.Job(job.JobId);
                    _targets.Add(new DeskTarget(def.Id, def.Name, def.DestinationId, def.PayloadKg, def.FairingId));
                }
            }

            DeskTarget kept = null;
            foreach (DeskTarget target in _targets)
            {
                if (target.JobId == TargetId)
                {
                    kept = target;
                }
            }

            if (kept == null)
            {
                _targetChosen = false;
                kept = _targets.Count > 0 ? _targets[0] : null;
            }

            _target = kept;
            Ask();
            AskProposals();
            Version++;
        }

        /// <summary>
        /// Until the player picks a job, the desk aims at the first one the block as built does not carry with margin — the job that
        /// sends a player to the desk (UX §1.2) — once the first reading says which that is.
        /// </summary>
        void AimOnce()
        {
            DeskReading reading = Reading;
            if (_targetChosen || reading == null || reading.Readout.JobFits == null)
            {
                return;
            }

            foreach (DraftJobFit fit in reading.Readout.JobFits)
            {
                if (fit.CurrentFit.State == FitState.Fits)
                {
                    continue;
                }

                _targetChosen = true;
                if (fit.JobId != TargetId)
                {
                    Aim(fit.JobId);
                }

                return;
            }

            _targetChosen = reading.Readout.JobFits.Count > 0;
        }

        void Aim(string jobId)
        {
            foreach (DeskTarget target in _targets)
            {
                if (target.JobId == jobId && target.JobId != TargetId)
                {
                    _target = target;
                    Ask();
                    AskProposals();
                    Version++;
                    return;
                }
            }
        }

        public void SetTarget(string jobId)
        {
            _targetChosen = true;
            Aim(jobId);
        }

        void Ask()
        {
            if (Draft != null)
            {
                _sources.Readings.Ask(Question());
            }
        }

        void AskProposals()
        {
            // Not while a draft is being proven: each proof coming in moves the revision, and the engineer's search is seconds of work.
            if (Draft == null || _proving.Status == DeskProofStatus.Running)
            {
                return;
            }

            string key = ProposalsKey();
            if (key == _proposalsFor)
            {
                return;
            }

            _proposalsFor = key;
            _sources.Readings.AskProposals(new DeskQuestion(key, DesignId, Built, TargetId, ProposalTarget()));
        }

        /// <summary>
        /// What the proposals depend on that the desk can see change: the design's block, the target, and which engines are qualified.
        /// They are not asked again for every revision (a proof coming in moves it, and the search is seconds).
        /// </summary>
        string ProposalsKey()
        {
            var key = new System.Text.StringBuilder(DesignId).Append('|').Append(Block).Append('|').Append(TargetId);
            foreach (EngineLineView engine in _engines)
            {
                key.Append('|').Append(engine.Qualified ? '1' : '0');
            }

            return key.ToString();
        }

        string _proposalsFor = string.Empty;

        DeskQuestion Question() => new DeskQuestion(string.Empty, DesignId, Draft, TargetId, ProposalTarget());

        ProposalTarget ProposalTarget() => _target == null ? null : new ProposalTarget(_target.DestinationId, _target.PayloadKg, _target.FairingId);

        // ---- The sheet -------------------------------------------------------------------------------------------------------------

        public void SetEngine(int stage, string engineId)
        {
            SheetOptions options = Options;
            StageOptions allowed = options == null ? null : stage == 0 ? options.Booster : options.Upper;
            if (allowed == null || !Contains(allowed.EngineIds, engineId))
            {
                return;
            }

            Edit(sheet => Stage(sheet, stage).EngineId = engineId);
        }

        public void StepEngines(int stage, int by)
        {
            int most = Options == null ? int.MaxValue : (stage == 0 ? Options.Booster : Options.Upper).MaxEngines;
            Edit(sheet => Stage(sheet, stage).EngineCount = Math.Max(1, Math.Min(most, Stage(sheet, stage).EngineCount + by)));
        }

        public void StepTank(int stage, int by)
        {
            int most = Options == null ? int.MaxValue : (stage == 0 ? Options.Booster : Options.Upper).TankLengthsM.Count;
            Edit(sheet => Stage(sheet, stage).TankSteps = Math.Max(1, Math.Min(most, Stage(sheet, stage).TankSteps + by)));
        }

        public void SetFairing(string fairingId)
        {
            if (Options == null || !Contains(Options.FairingIds, fairingId))
            {
                return;
            }

            Edit(sheet => sheet.FairingId = fairingId);
        }

        public void Apply(int proposal)
        {
            DeskProposals proposals = Proposals;
            if (proposals == null || proposal < 0 || proposal >= proposals.Proposals.Count || !proposals.Proposals[proposal].Found)
            {
                return;
            }

            DesignSheet sheet = proposals.Proposals[proposal].Sheet;
            Edit(draft =>
            {
                draft.Booster = sheet.Booster.Copy();
                draft.Upper = sheet.Upper.Copy();
                draft.FairingId = sheet.FairingId;
            });
        }

        public void Discard()
        {
            if (Built == null)
            {
                return;
            }

            DesignSheet built = Built;
            Edit(draft =>
            {
                draft.Booster = built.Booster.Copy();
                draft.Upper = built.Upper.Copy();
                draft.FairingId = built.FairingId;
            });
        }

        /// <summary>One change to the draft. Not while it is being proven: the proof is of the sheet as it was asked.</summary>
        void Edit(Action<DesignSheet> change)
        {
            if (Draft == null || _proving.Status == DeskProofStatus.Running)
            {
                return;
            }

            DesignSheet before = Draft.Copy();
            change(Draft);
            if (Draft.SameAs(before))
            {
                return;
            }

            // The last proof's rehearsals were another sheet's.
            _proving.Clear();
            MarkProposal();
            Ask();
            Version++;
        }

        void MarkProposal()
        {
            ProposalOnDesk = -1;
            DeskProposals proposals = Proposals;
            if (proposals == null || Draft == null)
            {
                return;
            }

            for (int i = 0; i < proposals.Proposals.Count; i++)
            {
                if (proposals.Proposals[i].Found && proposals.Proposals[i].Sheet.SameAs(Draft))
                {
                    ProposalOnDesk = i;
                    return;
                }
            }
        }

        static StageDesign Stage(DesignSheet sheet, int stage) => stage == 0 ? sheet.Booster : sheet.Upper;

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

        // ---- Commands --------------------------------------------------------------------------------------------------------------

        public void Prove()
        {
            if (Draft != null)
            {
                _proving.Prove(DesignId, Draft);
                Version++;
            }
        }

        public void CancelProof()
        {
            _proving.Cancel();
            Version++;
        }

        public CommandResult Commit()
        {
            CommandResult result = _commands.Do(new CommitDesignBlock(DesignId, Draft));
            if (result.Accepted)
            {
                // The proofs asked of the draft are the new block's now: they fly on, the desk only stops listing them.
                _proving.Release();
                Follow();
            }

            return result;
        }

        public CommandResult Qualify(string engineId)
        {
            CommandResult result = _commands.Do(new QualifyEngine(engineId));
            if (result.Accepted)
            {
                Follow();
            }

            return result;
        }
    }
}

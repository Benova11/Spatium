using System;
using System.Collections.Generic;
using System.Linq;
using Spatium.Company.Commands;
using Spatium.Company.Definitions;
using Spatium.Company.Rules;
using Spatium.Company.State;

namespace Spatium.Tests.EditMode.Company.Strategies
{
    /// <summary>How a strategy plays. Every field is one decision rule; <see cref="StrategyBot"/> applies them each month.</summary>
    public sealed class StrategyRules
    {
        public string Name = string.Empty;

        /// <summary>Which open jobs it signs (prizes are flown, not signed).</summary>
        public Func<JobDefinition, bool> Signs = _ => true;

        /// <summary>Flies a job on a design that only reaches it marginally (below the safe margin); otherwise it redesigns first.</summary>
        public bool AcceptsMarginal;

        /// <summary>The chief engineer's proposal it builds when nothing it has can carry a signed job.</summary>
        public ProposalTag Proposal = ProposalTag.Reliable;

        /// <summary>Changes the rocket at all when nothing it has can carry a signed job (false: flies only the rocket as built).</summary>
        public bool Redesigns = true;

        /// <summary>Builds proposals that need a new engine (qualifying it first).</summary>
        public bool QualifiesForProposals = true;

        /// <summary>Works overtime when no rocket is ready and a signed job is due within this many months; -1 = never.</summary>
        public int OvertimeLeadMonths = -1;

        /// <summary>Overtime only for a job that pays at least this much, M (0 = for any job).</summary>
        public double OvertimeMinimumPayM;

        /// <summary>Overtime only in a month where it rolls a rocket out at once (the paper strategies work it whenever a job is due).</summary>
        public bool OvertimeOnlyToFinishARocket;

        /// <summary>What its job flights carry in their spare room.</summary>
        public SpareRoomUse SpareRoom = SpareRoomUse.MarketCargo;

        public QuestionAnswer OnGrounding = QuestionAnswer.Expedite;
        public QuestionAnswer OnUndercut = QuestionAnswer.MatchPrice;

        /// <summary>Goes for a prize job once it is open.</summary>
        public bool FliesPrizes;

        /// <summary>Called first every month (qualify an engine, commit a set design, plan the band).</summary>
        public Action<CompanyRig> EachMonth = _ => { };
    }

    /// <summary>
    /// Plays a year through the session's commands only, as a player would: sign, design for what it cannot carry, give the go to
    /// every flight that can fly now (in deadline order), work overtime, answer questions, end the month.
    /// </summary>
    public sealed class StrategyBot
    {
        readonly StrategyRules _rules;

        public StrategyBot(StrategyRules rules) => _rules = rules;

        public CompanyState Play(CompanyRig rig, string seed)
        {
            rig.Start(seed);
            var guard = 0;
            while (rig.State.Outcome == CompanyOutcome.Running && guard++ < 200)
            {
                var month = rig.State.Month;
                _rules.EachMonth(rig);
                foreach (var j in rig.State.Jobs.ToArray())
                    if (j.Status == JobStatus.Open && !rig.Scenario.Job(j.JobId).IsPrize && _rules.Signs(rig.Scenario.Job(j.JobId)))
                        rig.Do(new SignJob(j.JobId));
                for (var pass = 0; pass < 4; pass++)
                {
                    Answer(rig);
                    if (!FlyOne(rig))
                        break;
                }
                Answer(rig);
                rig.Do(new EndMonth());
                Answer(rig);
                if (rig.State.Month == month && rig.State.Outcome == CompanyOutcome.Running)
                    rig.Do(new EndMonth());
            }
            return rig.State;
        }

        bool FlyOne(CompanyRig rig)
        {
            var s = rig.State;
            var jobs = s.Jobs.Where(j => j.Status == JobStatus.Signed || (_rules.FliesPrizes && j.Status == JobStatus.Open && rig.Scenario.Job(j.JobId).IsPrize &&
                                                                        s.Month >= rig.Scenario.Destination(rig.Scenario.Job(j.JobId).DestinationId).OpenFromMonth))
                .OrderBy(j => j.DeadlineMonth).ToList();
            foreach (var j in jobs)
            {
                var def = rig.Scenario.Job(j.JobId);
                var entry = rig.State.Manifest.FirstOrDefault(e => e.JobIds.Contains(def.Id));
                if (entry == null)
                {
                    var d = EnsureDesign(rig, def);
                    if (d != null && def.IsPrize)
                        rig.Do(new PlanFlight(d.Id, def.DestinationId, new[] { def.Id }, SpareRoomUse.LeaveEmpty));
                    entry = rig.State.Manifest.FirstOrDefault(e => e.JobIds.Contains(def.Id));
                }
                if (entry == null)
                    continue;
                if (!_rules.AcceptsMarginal)
                {
                    var fit = rig.Fit.Fit(rig.State, rig.State.Design(entry.DesignId), def.DestinationId, Load(rig, entry), def.FairingId).State;
                    if (fit != FitState.Fits)
                    {
                        if (EnsureDesign(rig, def, entry.DesignId) == null)
                            continue;
                        entry = rig.State.Manifest.FirstOrDefault(e => e.JobIds.Contains(def.Id));
                        if (entry == null)
                            continue;
                    }
                }
                if (entry.SpareRoom != _rules.SpareRoom)
                    rig.Do(new SetSpareRoom(entry.Id, _rules.SpareRoom));
                if (rig.State.Factory.RocketsReady < 1 && _rules.OvertimeLeadMonths >= 0 && rig.State.Factory.OvertimeMonth != rig.State.Month &&
                    j.DeadlineMonth <= rig.State.Month + _rules.OvertimeLeadMonths && j.PayM >= _rules.OvertimeMinimumPayM &&
                    (!_rules.OvertimeOnlyToFinishARocket || rig.State.Factory.Progress + rig.Scenario.Tunables.Factory.OvertimeBoost >= 1))
                    rig.Do(new WorkOvertime());
                if (rig.Do(new GoForLaunch(entry.Id)).Accepted)
                    return true;
            }
            return false;
        }

        static double Load(CompanyRig rig, ManifestEntry entry) => entry.JobIds.Sum(id => rig.Scenario.Job(id).PayloadKg);

        /// <summary>A design that can carry the job (with margin unless marginal is accepted); builds the chosen proposal when there is none.</summary>
        DesignState EnsureDesign(CompanyRig rig, JobDefinition job, string onDesign = null)
        {
            var have = Carrier(rig, job);
            if (have != null)
                return have;
            if (!_rules.Redesigns)
                return null;
            var proposal = Propose(rig, onDesign ?? "d1", job);
            if (!proposal.Found)
                return null;
            if (proposal.NeedsQualification.Count > 0)
            {
                if (_rules.QualifiesForProposals)
                    foreach (var e in proposal.NeedsQualification)
                        if (rig.State.EngineLine(e).QualificationReadyMonth < 0)
                            rig.Do(new QualifyEngine(e));
                return null;
            }
            rig.Do(new CommitDesignBlock(onDesign ?? "d1", proposal.Sheet));
            return Carrier(rig, job);
        }

        // The chief engineer's answer depends on the design's sheet, the heritage and the engine lines: asked again with those unchanged
        // (a bot waiting for a qualification asks every pass), it is the same — so the bot remembers it, as a player would.
        readonly Dictionary<string, DesignProposal> _asked = new Dictionary<string, DesignProposal>();

        DesignProposal Propose(CompanyRig rig, string designId, JobDefinition job)
        {
            var s = rig.State;
            var key = s.Seed + "|" + designId + "|" + s.Design(designId).Block + "|" + job.Id + "|" + s.Flights.Count + "|" +
                      string.Join(",", s.Engines.Select(e => e.EngineId + e.Qualified + e.UnitsBuilt));
            if (!_asked.TryGetValue(key, out var p))
            {
                p = rig.Chief.Propose(s, designId, new ProposalTarget(job.DestinationId, job.PayloadKg, job.FairingId)).First(x => x.Tag == _rules.Proposal);
                _asked[key] = p;
            }
            return p;
        }

        DesignState Carrier(CompanyRig rig, JobDefinition job)
        {
            foreach (var d in rig.State.Designs)
            {
                if (rig.Engines.NeedingQualification(rig.State, d.Sheet).Count > 0)
                    continue;
                var fit = rig.Fit.Fit(rig.State, d, job.DestinationId, job.PayloadKg, job.FairingId).State;
                if (fit == FitState.Fits || (fit == FitState.Marginal && _rules.AcceptsMarginal))
                    return d;
            }
            return null;
        }

        void Answer(CompanyRig rig)
        {
            while (rig.State.Questions.Count > 0)
            {
                var q = rig.State.Questions[0];
                rig.Do(new AnswerQuestion(q.Id, q.Kind == QuestionKind.ExpediteInvestigation ? _rules.OnGrounding : _rules.OnUndercut));
            }
        }
    }

    /// <summary>The four strategies of the paper playtest, as precise rules (the paper's own bots are not in the repo).</summary>
    public static class YearOneStrategies
    {
        /// <summary>Rush all three opening jobs: qualify Vela at once, sign everything, fly marginal loads, overtime, expedite.</summary>
        public static StrategyRules Rush() => new StrategyRules
        {
            Name = "rush", Signs = _ => true, AcceptsMarginal = true, Proposal = ProposalTag.Reliable, OvertimeLeadMonths = 2, SpareRoom = SpareRoomUse.MarketCargo,
            OnGrounding = QuestionAnswer.Expedite, OnUndercut = QuestionAnswer.MatchPrice, FliesPrizes = true,
            EachMonth = rig =>
            {
                if (rig.State.Month == 0)
                    rig.Do(new QualifyEngine("vela"));
            },
        };

        /// <summary>Specialise on polar plus the constellation: a 30-satellite polar band from January riding in the spare room of polar job flights; polar and low-orbit jobs only, with margin.</summary>
        public static StrategyRules PolarAndBand() => new StrategyRules
        {
            Name = "polar + band", Signs = j => j.DestinationId == "polar" || j.DestinationId == "leo", AcceptsMarginal = false, Proposal = ProposalTag.Reliable,
            SpareRoom = SpareRoomUse.SatellitesThenMarketCargo, OnGrounding = QuestionAnswer.Expedite, OnUndercut = QuestionAnswer.MatchPrice,
            EachMonth = rig =>
            {
                if (rig.State.Month == 0)
                    rig.Do(new SetUpConstellation("polar", 30));
            },
        };

        /// <summary>Play safe: low-orbit jobs and Meridian, only with margin, no new engines, no overtime, investigations at normal pace.</summary>
        public static StrategyRules Safe() => new StrategyRules
        {
            Name = "safe", Signs = j => j.DestinationId == "leo" || j.Id == "meridian", AcceptsMarginal = false, Proposal = ProposalTag.Reliable,
            QualifiesForProposals = false, SpareRoom = SpareRoomUse.MarketCargo, OnGrounding = QuestionAnswer.NormalPace, OnUndercut = QuestionAnswer.MatchPrice,
        };

        /// <summary>
        /// Gamble on the single new engine line: qualify Halcyon in January and, once qualified, rebuild Wren with Halcyon on both stages
        /// (12-step booster ×5, 7-step upper ×1, wide nose cover); sign everything, fly with margin, expedite.
        /// </summary>
        public static StrategyRules Gamble() => new StrategyRules
        {
            Name = "gamble", Signs = _ => true, AcceptsMarginal = false, Proposal = ProposalTag.Reliable, SpareRoom = SpareRoomUse.MarketCargo,
            OnGrounding = QuestionAnswer.Expedite, OnUndercut = QuestionAnswer.MatchPrice, FliesPrizes = true,
            EachMonth = rig =>
            {
                if (rig.State.Month == 0)
                    rig.Do(new QualifyEngine("hal"));
                if (rig.State.EngineLine("hal").Qualified && rig.State.Designs[0].Sheet.Booster.EngineId != "hal")
                    rig.Do(new CommitDesignBlock("d1", new DesignSheet(new StageDesign("hal", 5, 12), new StageDesign("hal", 1, 7), "wide")));
            },
        };
    }
}

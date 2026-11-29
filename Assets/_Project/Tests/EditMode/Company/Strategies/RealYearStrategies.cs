using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Spatium.Company.Commands;
using Spatium.Company.Rules;
using Spatium.Company.State;

namespace Spatium.Tests.EditMode.Company.Strategies
{
    /// <summary>
    /// The strategies the real-numbers year is balanced on (S8 T2), as precise rules for <see cref="StrategyBot"/>. Each is a way a
    /// person might plausibly play; none reads the seed or the future.
    /// </summary>
    public static class RealYearStrategies
    {
        /// <summary>
        /// Passive: flies only what the rocket as built carries with margin (signing a job only when it already fits), never changes the
        /// rocket, never sells the spare room, no overtime, investigations at normal pace.
        /// </summary>
        public static StrategyRules Passive() => new StrategyRules
        {
            Name = "passive", Signs = _ => false, AcceptsMarginal = false, Redesigns = false, QualifiesForProposals = false, SpareRoom = SpareRoomUse.LeaveEmpty,
            OnGrounding = QuestionAnswer.NormalPace, OnUndercut = QuestionAnswer.MatchPrice,
            EachMonth = rig =>
            {
                foreach (var j in rig.State.Jobs.ToArray())
                {
                    var def = rig.Scenario.Job(j.JobId);
                    if (j.Status == JobStatus.Open && !def.IsPrize && rig.Fit.Fit(rig.State, rig.State.Designs[0], def.DestinationId, def.PayloadKg, def.FairingId).State == FitState.Fits)
                        rig.Do(new SignJob(def.Id));
                }
            },
        };

        /// <summary>
        /// Cautious: low-orbit and polar jobs only, flown with margin; stretches the rocket when a signed job needs it (the engineer's
        /// reliable proposal) but opens no new engine line; sells the spare room; no overtime; investigations at normal pace.
        /// </summary>
        public static StrategyRules Cautious() => new StrategyRules
        {
            Name = "cautious", Signs = j => j.DestinationId == "leo" || j.DestinationId == "polar", AcceptsMarginal = false, Proposal = ProposalTag.Reliable,
            QualifiesForProposals = false, SpareRoom = SpareRoomUse.MarketCargo, OnGrounding = QuestionAnswer.NormalPace, OnUndercut = QuestionAnswer.MatchPrice,
        };

        /// <summary>
        /// Bold: signs everything, flies marginal loads, takes the engineer's cheap proposal (a stretch, ready in a month), works overtime,
        /// expedites investigations, and goes for the prize with whatever it has by then.
        /// </summary>
        public static StrategyRules Bold() => new StrategyRules
        {
            Name = "bold", Signs = _ => true, AcceptsMarginal = true, Proposal = ProposalTag.Cheap, QualifiesForProposals = true, OvertimeLeadMonths = 2, OvertimeMinimumPayM = 60, OvertimeOnlyToFinishARocket = true,
            SpareRoom = SpareRoomUse.MarketCargo, OnGrounding = QuestionAnswer.Expedite, OnUndercut = QuestionAnswer.MatchPrice, FliesPrizes = true,
        };

        /// <summary>
        /// Engineering-led: opens the second engine line in January (qualifies Vela), builds the engineer's reliable proposals, signs
        /// everything but flies only with margin, expedites, and goes for the prize.
        /// </summary>
        public static StrategyRules EngineeringLed() => new StrategyRules
        {
            Name = "engineering-led", Signs = _ => true, AcceptsMarginal = false, Proposal = ProposalTag.Reliable, QualifiesForProposals = true, OvertimeLeadMonths = 1, OvertimeMinimumPayM = 100, OvertimeOnlyToFinishARocket = true,
            SpareRoom = SpareRoomUse.MarketCargo, OnGrounding = QuestionAnswer.Expedite, OnUndercut = QuestionAnswer.MatchPrice, FliesPrizes = true,
            EachMonth = rig =>
            {
                if (rig.State.Month == 0)
                    rig.Do(new QualifyEngine("vela"));
            },
        };

        /// <summary>
        /// The new engine: qualifies Halcyon in January and builds the engineer's capable proposals (the most payload within a cost
        /// ceiling); signs everything, flies with margin, expedites, goes for the prize.
        /// </summary>
        public static StrategyRules NewEngine() => new StrategyRules
        {
            Name = "new engine", Signs = _ => true, AcceptsMarginal = false, Proposal = ProposalTag.Capable, QualifiesForProposals = true,
            SpareRoom = SpareRoomUse.MarketCargo, OnGrounding = QuestionAnswer.Expedite, OnUndercut = QuestionAnswer.MatchPrice, FliesPrizes = true,
            EachMonth = rig =>
            {
                if (rig.State.Month == 0)
                    rig.Do(new QualifyEngine("hal"));
            },
        };

        /// <summary>
        /// The network: a 30-satellite polar band from January, riding in the spare room of polar flights; polar and low-orbit jobs
        /// only, with margin, the engineer's reliable proposals without a new engine line.
        /// </summary>
        public static StrategyRules Network() => new StrategyRules
        {
            Name = "network", Signs = j => j.DestinationId == "polar" || j.DestinationId == "leo", AcceptsMarginal = false, Proposal = ProposalTag.Reliable,
            QualifiesForProposals = false, SpareRoom = SpareRoomUse.SatellitesThenMarketCargo, OnGrounding = QuestionAnswer.Expedite,
            OnUndercut = QuestionAnswer.MatchPrice,
            EachMonth = rig =>
            {
                if (rig.State.Month == 0)
                    rig.Do(new SetUpConstellation("polar", 30));
            },
        };

        public static IReadOnlyList<Func<StrategyRules>> All => new Func<StrategyRules>[] { Passive, Cautious, Bold, EngineeringLed, NewEngine, Network };
    }

    /// <summary>One played year in the figures the balance report needs.</summary>
    public sealed class YearResult
    {
        public string Seed;
        public double CashM;
        public bool Bankrupt;
        public int Flights, Failures, Stops;

        /// <summary>Jobs and the prize: delivered by you, delivered or held by the rival, and lost to nobody (expired, walked away).</summary>
        public int Yours, Rivals, Nobodys;

        public bool PrizeYours, PrizeRivals;

        public static YearResult Of(CompanyRig rig, CompanyState s)
        {
            var r = new YearResult
            {
                Seed = s.Seed, CashM = s.CashM, Bankrupt = s.Outcome == CompanyOutcome.Bankrupt,
                Flights = s.Flights.Count(f => f.Origin == FlightOrigin.Company), Failures = s.Flights.Count(f => f.Origin == FlightOrigin.Company && !f.Succeeded),
                Stops = StopCount(s),
            };
            foreach (var j in s.Jobs)
            {
                var prize = rig.Scenario.Job(j.JobId).IsPrize;
                if (j.Status == JobStatus.Delivered)
                {
                    r.Yours++;
                    r.PrizeYours |= prize;
                }
                else if (j.Status == JobStatus.RivalDelivered || j.Status == JobStatus.RivalSigned)
                {
                    r.Rivals++;
                    r.PrizeRivals |= prize;
                }
                else if (j.Status != JobStatus.Hidden)
                    r.Nobodys++;
            }
            return r;
        }

        /// <summary>The times "run to the next event" halts in a year: days with at least one default-stop event (events on one day are one stop).</summary>
        public static int StopCount(CompanyState s) => s.Events.Where(e => e.StopsByDefault).Select(e => e.DayOfYear).Distinct().Count();
    }

    /// <summary>A strategy over many seeds: the distribution of the year's end and the table row the balance report prints.</summary>
    public sealed class StrategySweep
    {
        public string Strategy;
        public readonly List<YearResult> Years = new List<YearResult>();

        public static StrategySweep Play(Func<StrategyRules> rules, Func<CompanyRig> rig, int seeds)
        {
            var sweep = new StrategySweep { Strategy = rules().Name };
            var r = rig();
            for (var seed = 1; seed <= seeds; seed++)
                sweep.Years.Add(YearResult.Of(r, new StrategyBot(rules()).Play(r, seed.ToString(CultureInfo.InvariantCulture))));
            return sweep;
        }

        public double MeanCashM => Years.Average(y => y.CashM);
        public double BankruptPercent => 100.0 * Years.Count(y => y.Bankrupt) / Years.Count;
        public double MeanStops => Years.Average(y => y.Stops);

        /// <summary>The rival's share of the jobs somebody flew or holds (the contested ones), percent.</summary>
        public double RivalSharePercent => 100.0 * Years.Sum(y => y.Rivals) / Math.Max(1, Years.Sum(y => y.Yours + y.Rivals));

        public double Percentile(double p)
        {
            var sorted = Years.Select(y => y.CashM).OrderBy(x => x).ToList();
            return sorted[Math.Min(sorted.Count - 1, (int)Math.Floor(p * sorted.Count))];
        }

        public const string Header =
            "strategy        | cash M: mean  p10  median  p90 | bankrupt % | flights (lost) | jobs: you  rival  nobody | rival share % | prize: you % rival % | stops: mean (min–max)";

        public string Row()
        {
            string F(double v, string f = "0.0") => v.ToString(f, CultureInfo.InvariantCulture);
            var n = (double)Years.Count;
            return new StringBuilder()
                .Append(Strategy.PadRight(15)).Append(" | ")
                .Append(F(MeanCashM, "0").PadLeft(12)).Append(F(Percentile(0.10), "0").PadLeft(6)).Append(F(Percentile(0.50), "0").PadLeft(7)).Append(F(Percentile(0.90), "0").PadLeft(6))
                .Append(" | ").Append(F(BankruptPercent).PadLeft(10)).Append(" | ")
                .Append((F(Years.Average(y => y.Flights)) + " (" + F(Years.Average(y => y.Failures), "0.00") + ")").PadLeft(14)).Append(" | ")
                .Append(F(Years.Average(y => y.Yours)).PadLeft(9)).Append(F(Years.Average(y => y.Rivals)).PadLeft(7)).Append(F(Years.Average(y => y.Nobodys)).PadLeft(8)).Append(" | ")
                .Append(F(RivalSharePercent, "0").PadLeft(13)).Append(" | ")
                .Append(F(100 * Years.Count(y => y.PrizeYours) / n, "0").PadLeft(10)).Append(F(100 * Years.Count(y => y.PrizeRivals) / n, "0").PadLeft(8)).Append("   | ")
                .Append(F(MeanStops)).Append(" (").Append(Years.Min(y => y.Stops)).Append('–').Append(Years.Max(y => y.Stops)).Append(')')
                .ToString();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Spatium.Company.Scenarios;
using Spatium.Company.State;

namespace Spatium.Tests.EditMode.Company.Strategies
{
    /// <summary>
    /// The four playtest strategies over 200 seeds. Expected values: the same strategies played by bots on the paper game itself in
    /// node (2026-11-29), so a difference here is the port's, not the strategy's. The paper playtest's reported figures (its own
    /// bots are not in the repo) are printed beside them; see the T2 report for why they differ. LongRun (about a minute when the
    /// machine is quiet): <c>tools/sim/core-test.sh --filter "TestCategory=LongRun&amp;FullyQualifiedName~Company"</c>.
    /// </summary>
    [Category("LongRun")]
    public sealed class StrategyTests
    {
        const int Seeds = 200;

        /// <summary>As <c>Sim/LongRunGate</c>: inside Unity only when <c>tools/sim/run-mission.sh</c> left its request file (that class is not in this test project).</summary>
        [SetUp]
        public void OnlyWhenRequested()
        {
#if UNITY_EDITOR
            if (!System.IO.File.Exists("Library/sim/run-request.json"))
                Assert.Ignore("LongRun: run tools/sim/run-mission.sh to play the strategies in Unity.");
#endif
        }

        public sealed class Expectation
        {
            public string Strategy;
            public Func<StrategyRules> Rules;
            public double MeanCashM;
            public double BankruptPercent;
            public double ReportedMeanCashM;
            public double ReportedBankruptPercent;
            public override string ToString() => Strategy;
        }

        static readonly Expectation[] PaperScenario =
        {
            new Expectation { Strategy = "rush", Rules = YearOneStrategies.Rush, MeanCashM = 59.1, BankruptPercent = 0.5, ReportedMeanCashM = 58, ReportedBankruptPercent = 3 },
            new Expectation { Strategy = "polar + band", Rules = YearOneStrategies.PolarAndBand, MeanCashM = 35.5, BankruptPercent = 1.0, ReportedMeanCashM = 41, ReportedBankruptPercent = 0 },
            new Expectation { Strategy = "safe", Rules = YearOneStrategies.Safe, MeanCashM = 24.5, BankruptPercent = 0, ReportedMeanCashM = 20, ReportedBankruptPercent = 0 },
            new Expectation { Strategy = "gamble", Rules = YearOneStrategies.Gamble, MeanCashM = 21.1, BankruptPercent = 5.0, ReportedMeanCashM = 27, ReportedBankruptPercent = 5 },
        };

        static (double mean, double median, double bankrupt) Play(Func<StrategyRules> rules, Func<CompanyRig> rig)
        {
            var cash = new List<double>();
            var bankrupt = 0;
            var r = rig();
            for (var seed = 1; seed <= Seeds; seed++)
            {
                var s = new StrategyBot(rules()).Play(r, seed.ToString());
                cash.Add(s.CashM);
                if (s.Outcome == CompanyOutcome.Bankrupt)
                    bankrupt++;
            }
            cash.Sort();
            return (cash.Average(), cash[cash.Count / 2], 100.0 * bankrupt / Seeds);
        }

        [TestCaseSource(nameof(PaperScenario))]
        public void A_strategy_on_the_paper_scenario_ends_the_year_where_the_paper_game_does(Expectation e)
        {
            var (mean, median, bankrupt) = Play(e.Rules, CompanyRig.Paper);
            TestContext.WriteLine($"{e.Strategy}: mean {mean:0.0} M (median {median:0.0}), bankrupt {bankrupt:0.0} % — paper engine {e.MeanCashM} M / {e.BankruptPercent} %; " +
                                  $"playtest report {e.ReportedMeanCashM} M / {e.ReportedBankruptPercent} %");
            Assert.That(mean, Is.EqualTo(e.MeanCashM).Within(1.0));
            Assert.That(bankrupt, Is.EqualTo(e.BankruptPercent).Within(1.0));
        }

        // The prototype's year one: the paper economy without the Moon prize (UX spec decision (a)) and with Relay-1's 0.6 M a month
        // (decision (b)). Expected: the paper engine without the prize (node, 2026-11-29: 40.9 / 35.5 / 24.5 / 8.3 M) plus about
        // 12 × 0.6 = 7.2 M of trial income (none of these bands is on Relay-1's shell, so it never joins one).
        static readonly Expectation[] YearOne =
        {
            new Expectation { Strategy = "rush", Rules = YearOneStrategies.Rush, MeanCashM = 40.9 + 7.2, BankruptPercent = 0.5 },
            new Expectation { Strategy = "polar + band", Rules = YearOneStrategies.PolarAndBand, MeanCashM = 35.5 + 7.2, BankruptPercent = 1.0 },
            new Expectation { Strategy = "safe", Rules = YearOneStrategies.Safe, MeanCashM = 24.5 + 7.2, BankruptPercent = 0 },
            new Expectation { Strategy = "gamble", Rules = YearOneStrategies.Gamble, MeanCashM = 8.3 + 7.2, BankruptPercent = 4.0 },
        };

        [TestCaseSource(nameof(YearOne))]
        public void A_strategy_on_the_year_one_scenario_gains_Relay_1s_income_and_loses_the_prize(Expectation e)
        {
            var (mean, median, bankrupt) = Play(e.Rules, CompanyRig.YearOne);
            TestContext.WriteLine($"{e.Strategy}: mean {mean:0.0} M (median {median:0.0}), bankrupt {bankrupt:0.0} % — expected about {e.MeanCashM:0.0} M / {e.BankruptPercent} %");
            Assert.That(mean, Is.EqualTo(e.MeanCashM).Within(2.0));
            Assert.That(bankrupt, Is.EqualTo(e.BankruptPercent).Within(2.0));
        }
    }
}

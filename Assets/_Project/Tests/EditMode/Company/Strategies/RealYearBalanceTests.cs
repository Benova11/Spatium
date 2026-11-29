using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace Spatium.Tests.EditMode.Company.Strategies
{
    /// <summary>
    /// The balance evidence for the real-numbers year (S8 T2): every strategy of <see cref="RealYearStrategies"/> over 200 seeds on the
    /// recorded stand-in, printed as the report's tables (cash distribution, bankruptcies, flights, jobs against the rival, the prize,
    /// stops per strategy and per seed). The assertions are wide bands on purpose — the table is the evidence, and the scenario's
    /// numbers are tuned against it, not against a pinned mean. LongRun (seconds):
    /// <c>tools/sim/core-test.sh --filter "TestCategory=LongRun&amp;FullyQualifiedName~RealYearBalance"</c>.
    /// </summary>
    [Category("LongRun")]
    public sealed class RealYearBalanceTests
    {
        const int Seeds = 200;

        /// <summary>As <c>Sim/LongRunGate</c>: inside Unity only when <c>tools/sim/run-mission.sh</c> left its request file.</summary>
        [SetUp]
        public void OnlyWhenRequested()
        {
#if UNITY_EDITOR
            if (!System.IO.File.Exists("Library/sim/run-request.json"))
                Assert.Ignore("LongRun: run tools/sim/run-mission.sh to play the strategies in Unity.");
#endif
        }

        [Test]
        public void No_strategy_dominates_the_passive_one_loses_and_the_rival_takes_its_share()
        {
            var sweeps = new Dictionary<string, StrategySweep>();
            var table = new StringBuilder(StrategySweep.Header + "\n");
            foreach (var rules in RealYearStrategies.All)
            {
                var sweep = StrategySweep.Play(rules, CompanyRig.Real, Seeds);
                sweeps[sweep.Strategy] = sweep;
                table.AppendLine(sweep.Row());
            }
            TestContext.WriteLine(table.ToString());

            var stops = new StringBuilder("stops per seed (seeds 1–40) | " + string.Join(" ", Enumerable.Range(1, 40).Select(i => i.ToString().PadLeft(2))) + "\n");
            foreach (var sweep in sweeps.Values)
                stops.AppendLine(sweep.Strategy.PadRight(27) + " | " + string.Join(" ", sweep.Years.Take(40).Select(y => y.Stops.ToString().PadLeft(2))));
            TestContext.WriteLine(stops.ToString());

            StrategySweep passive = sweeps["passive"], cautious = sweeps["cautious"], bold = sweeps["bold"], engineering = sweeps["engineering-led"];
            var engaged = new[] { cautious, bold, engineering };
            var ranked = engaged.OrderByDescending(s => s.MeanCashM).ToList();
            Assert.That(ranked[0].MeanCashM, Is.LessThan(1.35 * ranked[1].MeanCashM), "no strategy runs away from the next (target: within about a quarter)");
            Assert.That(passive.MeanCashM, Is.LessThan(0.75 * ranked[1].MeanCashM), "playing passively clearly loses to engaging");
            foreach (var s in engaged)
            {
                Assert.That(s.BankruptPercent, Is.LessThanOrEqualTo(20), s.Strategy + ": bankruptcy is possible, not common");
                Assert.That(s.RivalSharePercent, Is.InRange(12, 45), s.Strategy + ": the rival wins a meaningful share of the jobs somebody flew");
                Assert.That(s.MeanStops, Is.InRange(9, 16), s.Strategy + ": about twelve stops in a year");
            }
            Assert.That(engaged.Max(s => s.BankruptPercent), Is.GreaterThan(0), "and somebody does go bankrupt");
        }
    }
}

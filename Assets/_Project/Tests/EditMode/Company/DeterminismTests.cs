using System.Linq;
using NUnit.Framework;
using Spatium.Company.Commands;
using Spatium.Company.State;
using Spatium.Tests.EditMode.Company.Strategies;

namespace Spatium.Tests.EditMode.Company
{
    /// <summary>Same seed and same commands give the same state, bit for bit; undo is replay; a golden year is the change detector for the rules and numbers.</summary>
    public sealed class DeterminismTests
    {
        /// <summary>
        /// The year-one scenario, seed "golden", played by the rush strategy: the state's fingerprint with doubles rounded to 1e-6 (so
        /// Unity's runtime and .NET's agree). <b>A deliberate change detector, not a rule test</b> (gate-4 note): it asserts the code's own
        /// output, which rules §12 otherwise forbids, because the company game's promise is that a seed replays the same year — any change of a
        /// rule, a number or the draw order must be seen and owned. It says nothing about whether the year is right (PaperPortTests and
        /// CompanyRulesTests do). When a rule or a number changes on purpose, update this value in the same commit and say why.
        /// </summary>
        /// <para>2026-11-29 (S8 T2): moved from 16207352471412015417 on purpose — the state gained <c>Factory.LastBuiltMonth</c> and
        /// <c>CashWarningMonth</c>, the event table sends your own first-flight successes and firsts to the news wire, the idle-rocket and
        /// cash warnings are raised once, and month-end stops are dated on the month turn. The year itself (cash, flights, decisions) is the
        /// same; its stopping events went from 23 to 14, on 8 days.</para>
        /// <para>S8 T1: moved from 16937149760067210556 on purpose — the state gained its proof records (<c>CompanyState.Proofs</c>). Hashed
        /// without that one field the year is the old fingerprint exactly: nothing else moved.</para>
        /// <para>S8 T5: moved from 853304356043426481 on purpose — a proof record holds its verdict as a kind and numbers (gate-4 S8: five new
        /// fields) and no longer the stand-in's sentence for a refusal. Hashed without the new fields and with the old words put back, the
        /// year is the old fingerprint exactly: nothing else moved.</para>
        /// <para>S8 T10: moved from 2708604118246807604 on purpose — a flight record gained two notes of the app's (<c>Watched</c>,
        /// <c>Filed</c>: gate-4 B-3). Hashed without the two fields the year is the old fingerprint exactly: nothing else moved.</para>
        /// <para>S8 T4: moved from 16610871823889917332 on purpose — a job's state gained <c>Declined</c> (decline is a command now). Hashed
        /// without the field the year is the old fingerprint exactly: nothing else moved (the bots decline nothing).</para>
        const ulong GoldenFingerprint = 13776696343147352980UL;

        [Test]
        public void The_same_seed_and_commands_give_the_same_state_hash()
        {
            var a = new StrategyBot(YearOneStrategies.Rush()).Play(CompanyRig.YearOne(), "42");
            var rig = CompanyRig.YearOne();
            var b = new StrategyBot(YearOneStrategies.Rush()).Play(rig, "42");
            Assert.That(rig.Walker.Hash(b), Is.EqualTo(rig.Walker.Hash(a)));
            var c = new StrategyBot(YearOneStrategies.Rush()).Play(rig, "43");
            Assert.That(rig.Walker.Hash(c), Is.Not.EqualTo(rig.Walker.Hash(a)), "a different seed is a different year");
        }

        [Test]
        public void Replaying_the_command_history_reproduces_the_year_and_undo_is_replay()
        {
            var rig = CompanyRig.YearOne();
            var played = new StrategyBot(YearOneStrategies.PolarAndBand()).Play(rig, "7");
            var history = rig.Session.History.ToList();
            var hash = rig.Walker.Hash(played);
            Assert.That(history.OfType<AcceptProof>().Count(), Is.GreaterThan(3), "the year's proofs came in as commands");

            // The log alone replays the year: the replaying rig proves nothing itself — every proof is an AcceptProof command in the history.
            var replay = new CompanyRig(new Spatium.Company.Scenarios.YearOneScenario()) { ProvesAtOnce = false };
            replay.Start("7");
            foreach (var c in history)
                Assert.That(replay.Do(c).Accepted, c.Describe());
            Assert.That(replay.Walker.Hash(replay.State), Is.EqualTo(hash));

            var before = replay.Walker.Hash(replay.State);
            var mid = new CompanyRig(new Spatium.Company.Scenarios.YearOneScenario()) { ProvesAtOnce = false };
            mid.Start("7");
            foreach (var c in history.Take(history.Count / 2))
                mid.Do(c);
            var halfway = mid.Walker.Hash(mid.State);
            mid.Do(history[history.Count / 2]);
            Assert.That(mid.Session.Undo(), Is.True);
            Assert.That(mid.Walker.Hash(mid.State), Is.EqualTo(halfway));
            Assert.That(before, Is.EqualTo(hash));
        }

        [Test]
        public void A_refused_command_leaves_the_state_untouched()
        {
            var rig = CompanyRig.YearOne();
            rig.Start("1");
            var hash = rig.Walker.Hash(rig.State);
            var result = rig.Do(new SignJob("weather"));
            Assert.That(result.Accepted, Is.False);
            Assert.That(rig.Walker.Hash(rig.State), Is.EqualTo(hash));
            Assert.That(rig.State.Decisions, Is.Empty);
        }

        [Test]
        public void The_golden_year_is_unchanged()
        {
            var rig = CompanyRig.YearOne();
            var s = new StrategyBot(YearOneStrategies.Rush()).Play(rig, "golden");
            var hash = rig.Walker.RoundedHash(s, 1e-6);
            TestContext.WriteLine($"golden: {hash}UL, cash {s.CashM:0.000} M, {s.Flights.Count} flights, {s.Decisions.Count} decisions, {s.Events.Where(e => e.StopsByDefault).Select(e => e.DayOfYear).Distinct().Count()} stops ({s.Events.Count(e => e.StopsByDefault)} stopping events of {s.Events.Count}), outcome {s.Outcome}");
            Assert.That(s.Outcome, Is.EqualTo(CompanyOutcome.YearEnded));
            Assert.That(s.CashM, Is.EqualTo(35.550).Within(0.001));
            Assert.That(s.Flights.Count, Is.EqualTo(7));
            Assert.That(hash, Is.EqualTo(GoldenFingerprint), "change detector: the year replayed differently — if a rule or number changed on purpose, update GoldenFingerprint in the same commit");
        }
    }
}

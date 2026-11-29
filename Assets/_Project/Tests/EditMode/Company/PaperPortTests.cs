using System.Linq;
using NUnit.Framework;
using Spatium.Company.Commands;
using Spatium.Company.Random;
using Spatium.Company.Rules;
using Spatium.Company.State;

namespace Spatium.Tests.EditMode.Company
{
    /// <summary>
    /// The port against the paper game (<c>tools/paper/year-one.html</c>, run in node on 2026-11-29 for the expected values): its random
    /// numbers, its starting rocket, its learning curve, its chief engineer, and whole years played by one script seed for seed.
    /// </summary>
    public sealed class PaperPortTests
    {
        [Test]
        public void Keyed_random_draws_the_paper_games_numbers()
        {
            var random = new KeyedRandom();
            var r = random.Sequence(random.SeedOf("1", "flight0"));
            Assert.That(r.Next(), Is.EqualTo(0.9246119952294976));
            Assert.That(r.Next(), Is.EqualTo(0.22293399623595178));
            Assert.That(r.Next(), Is.EqualTo(0.05361118889413774));
            Assert.That(random.Sequence(random.SeedOf("year-one", "day0")).Next(), Is.EqualTo(0.5653745727613568));
        }

        [Test]
        public void The_starting_rocket_matches_the_paper_game()
        {
            var rig = CompanyRig.Paper();
            var s = rig.Start("1");
            var wren = rig.Mapper.ToFlight(s.Designs[0].Sheet);
            // Paper: 1.52 t low orbit, 1.18 t polar, 0.03 t high; 7.0 M a flight; thrust-to-weight 1.36 with the Lattice swarm (0.9 t).
            Assert.That(rig.Performance.MaxPayloadKg(s, wren, "leo"), Is.EqualTo(1520).Within(5));
            Assert.That(rig.Performance.MaxPayloadKg(s, wren, "polar"), Is.EqualTo(1180).Within(5));
            Assert.That(rig.Performance.MaxPayloadKg(s, wren, "high"), Is.EqualTo(30).Within(5));
            Assert.That(rig.Cost.Cost(s, s.Designs[0].Sheet).TotalM, Is.EqualTo(7.0).Within(0.05));
            Assert.That(rig.Performance.Estimate(s, wren, "leo", 900).LiftoffThrustToWeight, Is.EqualTo(1.36).Within(0.005));
        }

        [Test]
        public void Each_doubling_of_units_built_costs_fifteen_percent_less()
        {
            var rig = CompanyRig.Paper();
            Assert.That(rig.Engines.UnitCostM("torch", 1), Is.EqualTo(1.30).Within(1e-12));
            Assert.That(rig.Engines.UnitCostM("torch", 48) / rig.Engines.UnitCostM("torch", 24), Is.EqualTo(0.85).Within(1e-12));
            Assert.That(rig.Engines.UnitCostM("hal", 8), Is.EqualTo(1.60 * 0.85 * 0.85 * 0.85).Within(1e-12));
        }

        [Test]
        public void The_chief_engineer_proposes_what_the_paper_game_proposes()
        {
            var rig = CompanyRig.Paper();
            var s = rig.Start("1");
            var meridian = rig.Chief.Propose(s, "d1", new ProposalTarget("polar", 1150, "std"));
            Assert.That(Spec(meridian[0].Sheet), Is.EqualTo("7x5 torch / 7x1 torch / std"), "cheap");
            Assert.That(Spec(meridian[1].Sheet), Is.EqualTo("12x9 torch / 8x1 vela / std"), "capable");
            Assert.That(Spec(meridian[2].Sheet), Is.EqualTo("8x5 torch / 6x1 torch / std"), "reliable");
            Assert.That(meridian[1].NeedsQualification, Is.EquivalentTo(new[] { "vela" }));

            var halo = rig.Chief.Propose(s, "d1", new ProposalTarget("high", 600, "wide"));
            Assert.That(Spec(halo[0].Sheet), Is.EqualTo("10x6 torch / 4x1 vela / wide"), "cheap");
            Assert.That(Spec(halo[1].Sheet), Is.EqualTo("12x6 hal / 6x1 vela / wide"), "capable");
            Assert.That(Spec(halo[2].Sheet), Is.EqualTo("11x7 torch / 6x1 vela / wide"), "reliable");
            Assert.That(halo[2].FlightCostM, Is.EqualTo(9.79).Within(0.005));
        }

        static string Spec(DesignSheet d) =>
            $"{d.Booster.TankSteps}x{d.Booster.EngineCount} {d.Booster.EngineId} / {d.Upper.TankSteps}x{d.Upper.EngineCount} {d.Upper.EngineId} / {d.FairingId}";

        // The paper game run in node: sign Lattice and Meridian; fly Lattice in January; overtime in February; fly Meridian (and its
        // reflight) whenever it is signed; answer groundings "normal pace" and the price cut "match". Year-end cash, flights, successes,
        // Meridian's status and the news count, per seed.
        static readonly object[] ScriptedYears =
        {
            new object[] { "1", 16.046682056, 2, 2, JobStatus.Delivered, 23 },
            new object[] { "3", -9.729218916, 3, 1, JobStatus.Lost, 28 },
            new object[] { "9", 16.046682056, 2, 2, JobStatus.Delivered, 27 },
            new object[] { "10", 4.831603564, 3, 2, JobStatus.Delivered, 27 },
            new object[] { "16", 16.046682056, 2, 2, JobStatus.Delivered, 28 },
            new object[] { "25", 4.046682056, 2, 1, JobStatus.Delivered, 31 },
            new object[] { "26", 4.831603564, 3, 2, JobStatus.Delivered, 25 },
            new object[] { "37", 4.046682056, 2, 1, JobStatus.Delivered, 30 },
        };

        [TestCaseSource(nameof(ScriptedYears))]
        public void A_scripted_year_ends_where_the_paper_game_ends(string seed, double cash, int flights, int succeeded, JobStatus meridian, int news)
        {
            var rig = CompanyRig.Paper();
            rig.Start(seed);
            Assert.That(rig.Do(new SignJob("lattice1")).Accepted);
            Assert.That(rig.Do(new SignJob("meridian")).Accepted);
            Assert.That(rig.Do(new GoForLaunch(EntryFor(rig, "lattice1"))).Accepted);
            while (rig.State.Outcome == CompanyOutcome.Running)
            {
                AnswerAll(rig);
                if (rig.State.Month == 1)
                    rig.Do(new WorkOvertime());
                var entry = EntryFor(rig, "meridian");
                if (entry != null)
                    rig.Do(new GoForLaunch(entry));
                AnswerAll(rig);
                Assert.That(rig.Do(new EndMonth()).Accepted);
            }
            var s = rig.State;
            Assert.That(s.CashM, Is.EqualTo(cash).Within(1e-6));
            Assert.That(s.Flights.Count, Is.EqualTo(flights));
            Assert.That(s.Flights.Count(f => f.Succeeded), Is.EqualTo(succeeded));
            Assert.That(s.Job("meridian").Status, Is.EqualTo(meridian));
            Assert.That(s.News.Count, Is.EqualTo(news));
        }

        static string EntryFor(CompanyRig rig, string jobId) => rig.State.Manifest.FirstOrDefault(e => e.JobIds.Contains(jobId))?.Id;

        static void AnswerAll(CompanyRig rig)
        {
            while (rig.State.Questions.Count > 0)
            {
                var q = rig.State.Questions[0];
                rig.Do(new AnswerQuestion(q.Id, q.Kind == QuestionKind.ExpediteInvestigation ? QuestionAnswer.NormalPace : QuestionAnswer.MatchPrice));
            }
        }
    }
}

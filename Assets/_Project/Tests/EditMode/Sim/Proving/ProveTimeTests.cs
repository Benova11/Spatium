using System;
using System.Text;
using System.Threading;
using NUnit.Framework;
using Spatium.Core.Proving;
using Spatium.Core.Sheets;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Core.Support.Sheets;

namespace Spatium.Tests.EditMode.Sim.Proving
{
    /// <summary>
    /// Whole proofs, timed and counted (S8 T1, LongRun): the near misses of the spike's designs (#29, #33: a weak upper stage a few m/s
    /// short) get a proven payload from the lighter retrim, and the seeded search (a narrowed grid around the fitted kick first, the full grid only when it finds nothing) proves the
    /// same payload as the full grid in fewer flights. The seconds it prints are this machine's, for the report; only the simulation's
    /// figures are asserted.
    /// </summary>
    [Category("LongRun")]
    public sealed class ProveTimeTests
    {
        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        static int Threads => System.Math.Max(1, Environment.ProcessorCount - 1);

        static FlightProof Proof(AscentTrimSettings settings)
        {
            var runner = new AscentRunner(TestSimulation.EarthFactory());
            return new FlightProof(new AscentTrim(runner, new PadReadout(TestSimulation.EarthFactory()), settings), runner, settings);
        }

        static ProofResult Prove(FlightProof proof, int index) => proof.Prove(TestSheets.Build(SpikeDesigns.Get(index).Design), TestSheets.LowOrbit,
            new ProofOptions(TestVehicles.Cape, null), CancellationToken.None).GetAwaiter().GetResult();

        [TestCase(29)]
        [TestCase(33)]
        public void A_near_miss_with_a_weak_upper_stage_is_proven_at_a_lighter_payload(int index)
        {
            SpikeDesigns.Entry e = SpikeDesigns.Get(index);
            ProofResult result = Prove(Proof(AscentTrimSettings.Default(AscentMission.Lv1Parameters, Threads)), index);
            TestContext.WriteLine(result.ToString());
            TestContext.WriteLine(result.FindingLine);
            Assert.That(result.DesignTrim.Refusal, Is.EqualTo(TrimRefusal.WeakUpperStage), "at the payload it was drawn for the verdict stands");
            Assert.That(result.DesignTrim.Flight.Shortfall, Is.GreaterThan(0).And.LessThan(60), "a near miss");
            Assert.That(result.Flies, Is.True, result.Reason);
            Assert.That(result.JustShort, Is.True);
            Assert.That(result.Payload, Is.LessThan(e.Design.Payload).And.GreaterThan(0.94 * e.Design.Payload), "a few m/s are worth a few per cent of the payload");
            Assert.That(result.PayloadFlight.PeriapsisAltitude, Is.EqualTo(AscentMission.TargetAltitude).Within(5000));
            Assert.That(result.Reserve, Is.LessThan(0), "the reserve at the design payload is the shortfall");
            Assert.That(result.Finding, Is.EqualTo(ProofFinding.JustShort));
            Assert.That(result.ShortBy, Is.EqualTo(result.DesignTrim.Flight.Shortfall), "the kind's number: what the drawn payload was short by");
        }

        [Test]
        public void A_plainly_weak_upper_stage_is_refused_in_one_trim_and_said_to_be_too_weak()
        {
            // #20: a 22 m upper stage on one vacuum engine, thrust-to-weight about 0.45 at ignition.
            ProofResult result = Prove(Proof(AscentTrimSettings.Default(AscentMission.Lv1Parameters, Threads)), 20);
            TestContext.WriteLine(result.ToString());
            Assert.That(result.Flies, Is.False);
            Assert.That(result.Finding, Is.EqualTo(ProofFinding.UpperStageTooWeak));
            Assert.That(result.WeakStage(out double thrustToWeight), Is.EqualTo(1), "the upper stage of two");
            Assert.That(thrustToWeight, Is.GreaterThan(0.3).And.LessThan(0.6));
            Assert.That(result.Flights, Is.EqualTo(result.DesignTrim.Flights), "not flown again lighter");
        }

        /// <summary>
        /// LV-1's class (#7), a three-stage 3.7 m rocket (#25) and the 9 m rocket (#30), each proven on the whole grid and searched from the
        /// seed: the same payload within 1 %, in fewer flights. The seconds are printed for the report, not asserted.
        /// </summary>
        [Test]
        public void Searched_from_the_seed_a_proof_carries_the_same_payload_in_fewer_flights()
        {
            var report = new StringBuilder($"# | design | whole grid: flights, s, t | from the seed: flights, s, t | program from the seed ({Threads} threads)\n");
            AscentTrimSettings whole = AscentTrimSettings.Default(AscentMission.Lv1Parameters, Threads);
            FlightProof full = Proof(whole), seeded = Proof(whole.SearchedFromTheSeed(SeedKickSteps));
            foreach (int index in new[] { 7, 25, 30 })
            {
                ProofResult a = Prove(full, index);
                ProofResult b = Prove(seeded, index);
                report.AppendLine($"{index} | {SpikeDesigns.Get(index).Design} | {a.Flights}, {a.WallTime.TotalSeconds:F1} s, {a.Payload / 1000:F2} t | " +
                                  $"{b.Flights}, {b.WallTime.TotalSeconds:F1} s, {b.Payload / 1000:F2} t | {b.Trim.Reason}");
                Assert.That(a.Flies, Is.True, a.Reason);
                Assert.That(a.Payload, Is.EqualTo(SpikeDesigns.ProofOf(index).Payload).Within(0.01 * a.Payload), "the recorded proof");
                Assert.That(b.Flies, Is.True, b.Reason);
                Assert.That(b.Payload, Is.EqualTo(a.Payload).Within(0.01 * a.Payload), $"#{index}: the same payload within 1 %");
                Assert.That(b.Flights, Is.LessThan(a.Flights));
            }

            TestContext.WriteLine(report.ToString());
        }

        /// <summary>The seeded search's reach either side of the fitted kick (what the company's proof service is composed with).</summary>
        const int SeedKickSteps = 2;
    }
}

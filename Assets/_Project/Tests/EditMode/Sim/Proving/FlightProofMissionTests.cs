using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Proving;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Core.Support.Sheets;

namespace Spatium.Tests.EditMode.Sim.Proving
{
    /// <summary>
    /// The shipped proof on the autopilot spike's designs (S7 T1, LongRun): every one of the 49 trimmed — the 25 the spike flew reach 200 km
    /// with the program the trim chooses, the 24 others are refused for the spike's reason; three proofs land on the spike's flown payloads;
    /// proofs run at once equal the same proofs run one after another; the polar and sun-synchronous-like targets from the Cape.
    /// The program template is LV-1's (the shipping defaults' values).
    /// </summary>
    [Category("LongRun")]
    public sealed class FlightProofMissionTests
    {
        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        static int Threads => System.Math.Max(1, Environment.ProcessorCount - 1);

        static AscentRunner Runner => new AscentRunner(TestSimulation.EarthFactory());

        static AscentTrim Trim(AscentTrimSettings settings) => new AscentTrim(Runner, new PadReadout(TestSimulation.EarthFactory()), settings);

        static FlightProof Proof(AscentTrimSettings settings) => new FlightProof(Trim(settings), Runner, settings);

        static AscentTrimSettings Settings(int threads) => AscentTrimSettings.Default(AscentMission.Lv1Parameters, threads);

        static AscentTarget LowOrbit => AscentTarget.DueEast(TestVehicles.Cape, AscentMission.TargetAltitude);

        static IProofDesign Design(SpikeDesigns.Entry e) => SheetBuilder.Proof(e.Design, e.Numbers.Strength);

        [Test]
        public void The_spike_designs_fly_on_the_trimmed_program_or_are_refused_for_the_spikes_reason()
        {
            IReadOnlyList<SpikeDesigns.Entry> all = SpikeDesigns.All();
            AscentTrim trim = Trim(Settings(Threads));
            var table = new StringBuilder("# | design | T/W | expected | trim: verdict\n");
            var wrong = new List<string>();
            int flies = 0, refused = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (SpikeDesigns.Entry e in all)
            {
                AscentTrimResult r = trim.Search(Design(e).At(e.Design.Payload), TestVehicles.Cape, LowOrbit, CancellationToken.None, null);
                table.AppendLine($"{e.Index} | {e.Design} | {r.Facts.LiftOffThrustToWeight:F2} | {e.Expected} | {r.Refusal}: {r.Reason}");
                SpikeDesigns.Refusal got = r.Flies ? SpikeDesigns.Refusal.None
                    : r.Refusal == TrimRefusal.WeakUpperStage ? SpikeDesigns.Refusal.WeakUpperStage
                    : r.Refusal == TrimRefusal.NotEnoughDeltaV ? SpikeDesigns.Refusal.NotEnoughDeltaV
                    : (SpikeDesigns.Refusal)(-1);
                if (got != e.Expected)
                {
                    wrong.Add($"#{e.Index}: expected {e.Expected}, got {r.Refusal} ({r.Reason})");
                }

                if (r.Flies)
                {
                    flies++;
                    Assert.That(r.Flight.PeriapsisAltitude, Is.EqualTo(AscentMission.TargetAltitude).Within(5000), $"#{e.Index} {r.Reason}");
                }
                else
                {
                    refused++;
                }
            }

            table.AppendLine($"{flies} fly, {refused} refused; {clock.Elapsed.TotalSeconds:F0} s on {Threads} threads");
            TestContext.WriteLine(table.ToString());
            Assert.That(wrong, Is.Empty, string.Join("\n", wrong));
        }

        /// <summary>
        /// The payload by flying against the spike's own proofs (fly, read the reserve, refine), on the spike's programs: #4 13.64 t (pitch-over
        /// 35 m/s, kick 10°, 40 kPa), #7 (LV-1-like) 16.95 t (35, 7°, 40), #38 153.18 t (35, 8.5°, 55).
        /// </summary>
        [TestCase(4, 35.0, 10.0, 40000.0, 13640.0)]
        [TestCase(7, 35.0, 7.0, 40000.0, 16950.0)]
        [TestCase(38, 35.0, 8.5, 55000.0, 153180.0)]
        public void Prove_on_the_spikes_program_lands_on_the_spikes_flown_payload(int index, double pitchOver, double kickDegrees, double maxQ, double spikePayload)
        {
            AscentTrimSettings settings = Settings(Threads);
            var fixedProgram = new FixedTrim(Runner, AscentMission.Lv1Parameters.WithOpenLoop(pitchOver, kickDegrees * MathD.DegreesToRadians, maxQ));
            ProofResult result = new FlightProof(fixedProgram, Runner, settings).Prove(Design(SpikeDesigns.Get(index)), LowOrbit, new ProofOptions(TestVehicles.Cape, null),
                CancellationToken.None).GetAwaiter().GetResult();
            Report(result);
            Assert.That(result.Flies, Is.True, result.Reason);
            Assert.That(result.Payload, Is.EqualTo(spikePayload).Within(0.02 * spikePayload));
        }

        /// <summary>
        /// The whole proof — trim, payload by flying, engine-out checks at T+5…120 s — on the same three: the trim's program carries at least what the
        /// spike's hand-picked one did (it keeps the most Δv of 79 settings, the spike's among them or close).
        /// </summary>
        [TestCase(4, 13640.0)]
        [TestCase(7, 16950.0)]
        [TestCase(38, 153180.0)]
        public void Prove_on_the_trimmed_program_carries_at_least_the_spikes_payload(int index, double spikePayload)
        {
            ProofResult result = Proof(Settings(Threads)).Prove(Design(SpikeDesigns.Get(index)), LowOrbit,
                new ProofOptions(TestVehicles.Cape, new[] { 5.0, 30.0, 60.0, 90.0, 120.0 }), CancellationToken.None).GetAwaiter().GetResult();
            Report(result);
            Assert.That(result.Flies, Is.True, result.Reason);
            Assert.That(result.Payload, Is.GreaterThanOrEqualTo(0.98 * spikePayload));
        }

        static void Report(ProofResult result)
        {
            TestContext.WriteLine(result.ToString());
            foreach (PayloadTrial t in result.PayloadSearch?.Trials ?? Array.Empty<PayloadTrial>())
            {
                TestContext.WriteLine($"   payload {t.Payload / 1000:F3} t: {(t.Reached ? "orbit" : "no orbit")}, {t.ResidualDeltaV:F0} m/s left");
            }

            foreach (EngineOutFlight f in result.EngineOut)
            {
                TestContext.WriteLine($"   engine out at T+{f.Time:F0} s: {f.Outcome}");
            }
        }

        /// <summary>A trim that is no search: one given program, flown once at the design payload (the spike's proofs' programs).</summary>
        sealed class FixedTrim : IAscentTrim
        {
            readonly IAscentRunner _runner;
            readonly Spatium.Core.Flight.AscentParameters _program;

            public FixedTrim(IAscentRunner runner, Spatium.Core.Flight.AscentParameters program)
            {
                _runner = runner;
                _program = program;
            }

            public System.Threading.Tasks.Task<AscentTrimResult> Trim(FlightVehicle vehicle, Spatium.Core.Bodies.ILaunchSite site, AscentTarget target,
                CancellationToken cancellation, IProgress<int> flown = null) =>
                System.Threading.Tasks.Task.FromResult(Search(vehicle, site, target, cancellation, flown));

            public AscentTrimResult Search(FlightVehicle vehicle, Spatium.Core.Bodies.ILaunchSite site, AscentTarget target, CancellationToken cancellation, IProgress<int> flown)
            {
                AscentOutcome o = _runner.Fly(new AscentFlight(vehicle, site, _program, EngineOutPlan.None), cancellation);
                return new AscentTrimResult(o.ReachedOrbit ? TrimRefusal.None : TrimRefusal.NotEnoughDeltaV, o.Reason, _program, o, o.Facts, 1, o.ReachedOrbit ? 1 : 0);
            }
        }

        /// <summary>Proofs to a polar and a sun-synchronous-like orbit from the Cape (the launch azimuth for the inclination, then the closed loop in that plane).</summary>
        [TestCase(90.0)]
        [TestCase(97.4)]
        public void Prove_to_a_high_inclination_reaches_the_plane(double inclinationDegrees)
        {
            SpikeDesigns.Entry e = SpikeDesigns.Get(7);
            var target = new AscentTarget(AscentMission.TargetAltitude, inclinationDegrees * MathD.DegreesToRadians);
            ProofResult result = Proof(Settings(Threads)).Prove(Design(e), target, new ProofOptions(TestVehicles.Cape, null), CancellationToken.None).GetAwaiter().GetResult();
            TestContext.WriteLine(result.ToString());
            Assert.That(result.Flies, Is.True, result.Reason);
            Assert.That(result.PayloadFlight.Inclination * MathD.RadiansToDegrees, Is.EqualTo(inclinationDegrees).Within(0.1));
        }

        /// <summary>
        /// Eight proofs (a small grid: the seed and 8 settings, two engine-out times) run all at once on many threads equal the same eight run one
        /// after another on one thread, field for field (wall time aside).
        /// </summary>
        [Test]
        public void Eight_proofs_at_once_equal_the_same_eight_one_after_another()
        {
            int[] indices = { 4, 7, 14, 15, 32, 34, 38, 25 };
            AscentTrimSettings Small(int threads) => new AscentTrimSettings(AscentMission.Lv1Parameters, new[] { 35.0, 75.0 },
                new[] { 3 * MathD.DegreesToRadians, 7 * MathD.DegreesToRadians }, new[] { 40000.0, 55000.0 }, 35.0, 40000.0, 1.0, threads,
                AscentFlight.DefaultTimeLimit);
            var options = new ProofOptions(TestVehicles.Cape, new[] { 30.0, 90.0 });

            var serial = new List<string>();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (int i in indices)
            {
                serial.Add(Fingerprint(Proof(Small(1)).Prove(Design(SpikeDesigns.Get(i)), LowOrbit, options, CancellationToken.None).GetAwaiter().GetResult()));
            }

            double serialWall = clock.Elapsed.TotalSeconds;
            clock.Restart();
            var running = new List<System.Threading.Tasks.Task<ProofResult>>();
            foreach (int i in indices)
            {
                running.Add(Proof(Small(4)).Prove(Design(SpikeDesigns.Get(i)), LowOrbit, options, CancellationToken.None));
            }

            var parallel = new List<string>();
            foreach (System.Threading.Tasks.Task<ProofResult> task in running)
            {
                parallel.Add(Fingerprint(task.GetAwaiter().GetResult()));
            }

            TestContext.WriteLine($"serial {serialWall:F1} s, at once {clock.Elapsed.TotalSeconds:F1} s");
            for (int k = 0; k < indices.Length; k++)
            {
                TestContext.WriteLine($"#{indices[k]}: {serial[k]}");
                Assert.That(parallel[k], Is.EqualTo(serial[k]), $"design #{indices[k]}");
            }
        }

        /// <summary>Every simulation figure of a proof, round-trip formatted (wall time left out).</summary>
        static string Fingerprint(ProofResult r)
        {
            string F(double v) => v.ToString("R", CultureInfo.InvariantCulture);
            string O(AscentOutcome o) => o == null ? "-" : string.Join(",", o.Kind, o.Reason, F(o.ApoapsisAltitude), F(o.PeriapsisAltitude), F(o.Inclination),
                F(o.ResidualDeltaV), F(o.Shortfall), F(o.MaxDynamicPressure), F(o.MaxUtilisation), o.WorstJoint, F(o.Losses.Expended), F(o.Losses.Gravity),
                F(o.Losses.Drag), F(o.Losses.Steering), F(o.Losses.Pressure), o.Steps, F(o.FlightTime), o.EngineOutPart);
            var s = new StringBuilder();
            s.Append(r.Trim.Refusal).Append('|').Append(r.Trim.Reason).Append('|').Append(r.Trim.Flights).Append('|').Append(r.Trim.Working).Append('|');
            s.Append(O(r.Trim.Flight)).Append('|').Append(F(r.Payload)).Append('|').Append(O(r.PayloadFlight)).Append('|').Append(r.Flights);
            foreach (PayloadTrial t in r.PayloadSearch?.Trials ?? Array.Empty<PayloadTrial>())
            {
                s.Append('|').Append(F(t.Payload)).Append(':').Append(F(t.ResidualDeltaV));
            }

            foreach (EngineOutFlight f in r.EngineOut)
            {
                s.Append('|').Append(F(f.Time)).Append(':').Append(O(f.Outcome));
            }

            return s.ToString();
        }
    }
}

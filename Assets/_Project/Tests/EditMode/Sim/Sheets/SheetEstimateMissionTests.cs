using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using NUnit.Framework;
using Spatium.Core.Proving;
using Spatium.Core.Sheets;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Core.Support.Sheets;

namespace Spatium.Tests.EditMode.Sim.Sheets
{
    /// <summary>
    /// The hall estimate and the sized structure against the proof itself (S7 T4, LongRun: 49 proofs on the full trim grid, about 4,000
    /// flights). Every spike design is built by the shipped generator and proven; then
    /// <list type="bullet">
    /// <item>no design is refused because it breaks (on the stock parts 32 of them broke at a joint): each flies with every joint holding,
    /// or is refused for a flight reason — a weak upper stage, or not enough Δv;</item>
    /// <item>the estimate agrees with the proof on fly or refuse for at least 45 of the 49, and approves none that the proof refuses for a
    /// stage under a thrust-to-weight of 0.6;</item>
    /// <item>on every design that flies, the estimated payload is within a tenth of the proven one;</item>
    /// <item>the recorded proofs the fast tests use (<see cref="SpikeDesigns"/>) are still what the proof finds.</item>
    /// </list>
    /// The table it prints is the report's confusion table.
    /// </summary>
    [Category("LongRun")]
    public sealed class SheetEstimateMissionTests
    {
        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        [Test]
        public void The_estimate_agrees_with_the_proof_on_the_spike_designs()
        {
            int threads = System.Math.Max(1, Environment.ProcessorCount - 1);
            var runner = new AscentRunner(TestSimulation.EarthFactory());
            AscentTrimSettings settings = AscentTrimSettings.Default(AscentMission.Lv1Parameters, threads);
            var proof = new FlightProof(new AscentTrim(runner, new PadReadout(TestSimulation.EarthFactory()), settings), runner, settings);
            SheetEstimate hall = TestSheets.Estimate();

            var table = new StringBuilder("# | design | proof | estimate | proven t | estimated t\n");
            var counts = new SortedDictionary<string, int>();
            var wrong = new List<string>();
            var failures = new List<string>();
            double worstPayload = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (SpikeDesigns.Entry e in SpikeDesigns.All())
            {
                SheetVehicle vehicle = TestSheets.Build(e.Design);
                SheetEstimateResult estimate = hall.Estimate(vehicle.Mass, TestSheets.LowOrbit, TestVehicles.Cape);
                ProofResult result = proof.Prove(vehicle, TestSheets.LowOrbit, new ProofOptions(TestVehicles.Cape, null), CancellationToken.None).GetAwaiter().GetResult();
                AscentTrimResult trim = result.DesignTrim;
                bool flies = trim.Flies;
                string key = $"proof {trim.Refusal} / estimate {estimate.Verdict}";
                counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;
                table.AppendLine($"{e.Index} | {e.Design} | {trim.Refusal}: {trim.Reason} | {estimate.Reason} | {(flies ? TestSheets.F(result.Payload / 1000, 2) : "-")} | {TestSheets.F(estimate.Payload / 1000, 2)}");

                if (trim.Refusal != TrimRefusal.None && trim.Refusal != TrimRefusal.WeakUpperStage && trim.Refusal != TrimRefusal.NotEnoughDeltaV)
                {
                    failures.Add($"#{e.Index} is refused for {trim.Refusal}: {trim.Reason}");
                }

                if (flies != e.Flies)
                {
                    failures.Add($"#{e.Index}: the recorded verdict is {e.Expected}, the proof says {trim.Refusal}");
                }

                if (estimate.Flies != flies)
                {
                    wrong.Add($"#{e.Index} (proof {trim.Refusal}; estimate: {estimate.Reason})");
                    trim.Facts.WeakestUpperStage(out double weakest);
                    if (estimate.Flies && trim.Refusal == TrimRefusal.WeakUpperStage && weakest < 0.6)
                    {
                        failures.Add($"#{e.Index} is approved with a stage at thrust-to-weight {weakest:F2}");
                    }
                }

                if (flies)
                {
                    double error = estimate.Payload / result.Payload - 1;
                    worstPayload = System.Math.Max(worstPayload, System.Math.Abs(error));
                    if (System.Math.Abs(error) > 0.10)
                    {
                        failures.Add($"#{e.Index}: estimated {estimate.Payload / 1000:F2} t, proven {result.Payload / 1000:F2} t");
                    }

                    if (!(trim.Flight.MaxUtilisation < 1) || !(result.PayloadFlight.MaxUtilisation < 1))
                    {
                        failures.Add($"#{e.Index}: a joint at its limit ({trim.Flight.WorstJoint})");
                    }

                    double recorded = SpikeDesigns.ProofOf(e.Index).Payload;
                    if (System.Math.Abs(result.Payload - recorded) > 0.01 * recorded)
                    {
                        failures.Add($"#{e.Index}: the recorded proof is {recorded / 1000:F2} t, the proof finds {result.Payload / 1000:F2} t");
                    }
                }
            }

            foreach (KeyValuePair<string, int> count in counts)
            {
                table.AppendLine($"{count.Value} × {count.Key}");
            }

            table.AppendLine($"agree on {49 - wrong.Count} of 49; worst payload error on a flyable design {worstPayload:P1}; {clock.Elapsed.TotalSeconds:F0} s on {threads} threads");
            table.AppendLine("wrong: " + string.Join("; ", wrong));
            TestContext.WriteLine(table.ToString());
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
            Assert.That(49 - wrong.Count, Is.GreaterThanOrEqualTo(45), string.Join("\n", wrong));
        }
    }
}

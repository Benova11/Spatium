using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Proving;
using Spatium.Core.Sheets;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Core.Support.Sheets;

namespace Spatium.Tests.EditMode.Core.Sheets
{
    /// <summary>
    /// The hall estimate that knows upper stages (S7 T4), pure and instant. Its figures against the rocket equation and the orbit's
    /// arithmetic written out here; its verdicts and payloads against the flown proofs of the 49 spike designs as recorded
    /// (<see cref="SpikeDesigns"/>; the LongRun <c>SheetEstimateMissionTests</c> fly them again).
    /// </summary>
    public sealed class SheetEstimateTests
    {
        const double G0 = 9.80665;

        static SheetEstimateResult Estimate(SheetMassStatement vehicle) => TestSheets.Estimate().Estimate(vehicle, TestSheets.LowOrbit, TestVehicles.Cape);

        /// <summary>
        /// LV-1's figures by hand, on the mass statement's own sums. Lift-off: 9 × 850 kN × 300/327 over the weight at the pad's gravity
        /// μ/R². The booster's Δv: g₀·(327 − 0.2 × 27) s × ln(m₀/m₁). The second stage's, the 1.9 t fairing dropped after a tenth of its
        /// propellant: 363 s × g₀ × [ln(m/(m − 0.1p)) + ln((m − 0.1p − f)/(m − p − f))]; its thrust-to-weight 930 kN over its ignition
        /// weight with the fairing still on.
        /// </summary>
        [Test]
        public void The_stage_figures_are_the_rocket_equation_with_the_fairing_dropped_where_it_is_dropped()
        {
            var sheet = new RocketSheet("LV-1", new[] { new SheetStage(3.7, 48.0, "engine_booster", 9), new SheetStage(3.7, 6.0, "engine_vacuum", 1) },
                TestVehicles.Lv1Payload, TestSheets.Fairing);
            SheetMassStatement mass = TestSheets.Build(TestSheets.StockBuilder(), sheet).Mass;
            SheetEstimateResult estimate = Estimate(mass);

            double m0 = mass.LiftOffMass, p1 = mass.Stages[0].Propellant, p2 = mass.Stages[1].Propellant, fairing = 1900;
            double padGravity = TestBodies.EarthMu / (TestBodies.EarthRadius * TestBodies.EarthRadius);
            Assert.That(estimate.LiftOffThrustToWeight, Is.EqualTo(9 * 850000.0 * 300 / 327 / (m0 * padGravity)).Within(1e-9));
            Assert.That(estimate.LiftOffThrustToWeight, Is.EqualTo(1.44).Within(0.01), "LV-1 lifts off at 1.44");

            Assert.That(estimate.Stages[0].DeltaV, Is.EqualTo(G0 * (327 - 0.2 * 27) * System.Math.Log(m0 / (m0 - p1))).Within(1e-6));
            double m = m0 - mass.Stages[0].InertMass - p1;
            double second = 363 * G0 * (System.Math.Log(m / (m - 0.1 * p2)) + System.Math.Log((m - 0.1 * p2 - fairing) / (m - p2 - fairing)));
            Assert.That(estimate.Stages[1].DeltaV, Is.EqualTo(second).Within(0.5), "200 steps of the same logarithm");
            Assert.That(estimate.Stages[1].ThrustToWeight, Is.EqualTo(930000.0 / (m * G0)).Within(1e-9));
            Assert.That(estimate.Stages[1].BurnoutMass, Is.EqualTo(m - p2 - fairing).Within(1e-6));
            Assert.That(estimate.DeltaV, Is.EqualTo(estimate.Stages[0].DeltaV + estimate.Stages[1].DeltaV).Within(1e-9));
            Assert.That(estimate.Required, Is.EqualTo(estimate.DeltaV - estimate.Reserve).Within(1e-9));
        }

        /// <summary>
        /// The estimate against the flown proofs of all 49 designs (done-when: it agrees on fly or refuse for at least 45, and never approves
        /// a design the proof refuses for a stage under a thrust-to-weight of 0.6). Today's hall estimate approves 47 of the 49 (every one
        /// drawn with a positive margin). The table is the confusion table of the report.
        /// </summary>
        [Test]
        public void On_the_spike_designs_the_verdict_is_the_proofs()
        {
            var table = new StringBuilder("# | design | proof | estimate\n");
            var counts = new SortedDictionary<string, int>();
            var wrong = new List<string>();
            int hallApproves = 0;
            foreach (SpikeDesigns.Entry e in SpikeDesigns.All())
            {
                SheetEstimateResult estimate = Estimate(TestSheets.Build(e.Design).Mass);
                string key = $"proof {e.Expected} / estimate {estimate.Verdict}";
                counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;
                table.AppendLine($"{e.Index} | {e.Design} | {e.Expected} | {estimate.Verdict}: {estimate.Reason} (reserve {estimate.Reserve:F0} m/s)");
                hallApproves += e.Numbers.Margin >= 0 ? 1 : 0;
                if (estimate.Flies != e.Flies)
                {
                    wrong.Add($"#{e.Index} ({e.Expected}; {estimate.Reason})");
                }

                if (e.Expected == SpikeDesigns.Refusal.WeakUpperStage && estimate.Stages[estimate.WeakestUpperStage].ThrustToWeight < 0.6)
                {
                    Assert.That(estimate.Verdict, Is.EqualTo(SheetVerdict.UpperStageTooWeak), $"#{e.Index}: {estimate.Reason}");
                    Assert.That(estimate.Reason, Does.StartWith("upper stage too weak (thrust-to-weight 0."));
                }

                if (!estimate.Flies && !e.Flies)
                {
                    Assert.That(estimate.Verdict, Is.EqualTo(e.Expected == SpikeDesigns.Refusal.WeakUpperStage ? SheetVerdict.UpperStageTooWeak : SheetVerdict.NotEnoughSpeed),
                        $"#{e.Index}: the reason is the proof's");
                }
            }

            foreach (KeyValuePair<string, int> count in counts)
            {
                table.AppendLine($"{count.Value} × {count.Key}");
            }

            table.AppendLine($"agree on {49 - wrong.Count} of 49; the hall's Δv budget approves {hallApproves}; wrong: {string.Join("; ", wrong)}");
            TestContext.WriteLine(table.ToString());
            Assert.That(49 - wrong.Count, Is.GreaterThanOrEqualTo(45), string.Join("\n", wrong));
        }

        /// <summary>
        /// The estimate's lift-off thrust-to-weight is the proof's (gate-4 S1: one rule, <c>Vehicles.LiftOffThrustToWeight</c>). The
        /// estimate feeds it the mass statement at standard sea-level pressure and the body's reference radius; the proof reads the
        /// built vehicle standing on the pad, at the pad's own pressure and radius. On six designs of both families, two and three
        /// stages, 1.3 to 2.15 at lift-off, they agree within 0.1 % (measured: the estimate 0.02–0.05 % under the pad's figure).
        /// </summary>
        [TestCase(1)]
        [TestCase(7)]
        [TestCase(25)]
        [TestCase(30)]
        [TestCase(38)]
        [TestCase(47)]
        public void The_lift_off_thrust_to_weight_is_the_pads(int index)
        {
            SheetVehicle vehicle = TestSheets.Build(SpikeDesigns.Get(index).Design);
            double estimate = Estimate(vehicle.Mass).LiftOffThrustToWeight;
            double pad = new PadReadout(TestSimulation.EarthFactory()).Read(vehicle.AsDrawn, TestVehicles.Cape).LiftOffThrustToWeight;
            TestContext.WriteLine($"#{index}: estimate {estimate:F5}, pad {pad:F5} ({estimate / pad - 1:+0.000%;-0.000%})");
            Assert.That(pad, Is.GreaterThan(1.0));
            Assert.That(estimate, Is.EqualTo(pad).Within(0.001 * pad));
        }

        /// <summary>The estimated payload is within 10 % of the payload each of the 24 flyable designs was proven to carry (recorded proofs); 4 % at worst today.</summary>
        [Test]
        public void On_the_flyable_designs_the_payload_is_within_a_tenth_of_the_proven_one()
        {
            double worst = 0;
            var lines = new StringBuilder();
            foreach (SpikeDesigns.ProofRecord proof in SpikeDesigns.Proven)
            {
                SpikeDesigns.Entry e = SpikeDesigns.Get(proof.Index);
                double payload = Estimate(TestSheets.Build(e.Design).Mass).Payload;
                double error = payload / proof.Payload - 1;
                lines.AppendLine($"#{e.Index}: proven {proof.Payload / 1000:F2} t, estimated {payload / 1000:F2} t ({error:+0.0%;-0.0%}); the old budget's {e.Numbers.HallPayload / 1000:F2} t");
                worst = System.Math.Max(worst, System.Math.Abs(error));
                Assert.That(payload, Is.EqualTo(proof.Payload).Within(0.10 * proof.Payload), $"#{e.Index}");
            }

            TestContext.WriteLine(lines.Append($"worst {worst:P1}").ToString());
        }

        /// <summary>The payload is where the reserve runs out: at the estimated payload nothing is left (within the search's 0.1 %), and a tonne more is short.</summary>
        [Test]
        public void The_estimated_payload_is_where_the_reserve_runs_out()
        {
            SheetMassStatement mass = TestSheets.Build(SpikeDesigns.Get(7).Design).Mass;
            SheetEstimateResult estimate = Estimate(mass);
            Assert.That(estimate.Flies, Is.True);
            Assert.That(estimate.Payload, Is.GreaterThan(mass.PayloadMass), "a design with reserve carries more than it was drawn for");
            SheetEstimateResult atPayload = Estimate(mass.WithPayload(estimate.Payload));
            Assert.That(atPayload.Reserve, Is.InRange(0, 5));
            SheetEstimateResult over = Estimate(mass.WithPayload(estimate.Payload + 1000));
            Assert.That(over.Verdict, Is.EqualTo(SheetVerdict.NotEnoughSpeed));
            Assert.That(over.Reason, Does.StartWith("not enough speed (short by about "));
        }

        /// <summary>
        /// The orbit's arithmetic. A polar orbit from the Cape gives up the rotation's 465.10 m/s × cos 28.5° = 408.7 m/s; 400 km instead of
        /// 200 km costs the climb's energy-equivalent speed √(μ(2/R − 1/r₄₀₀)) − √(μ(2/R − 1/r₂₀₀)) = 111 m/s — each give or take the
        /// hold-altitude sum's own change (the upper stage starts slower, or aims at a slower orbit: under 20 m/s on a strong upper stage).
        /// An inclination under the latitude is not reached; a rocket heavier than its thrust does not lift off.
        /// </summary>
        [Test]
        public void The_orbit_costs_what_its_arithmetic_says()
        {
            SheetMassStatement mass = TestSheets.Build(SpikeDesigns.Get(7).Design).Mass;
            SheetEstimate estimate = TestSheets.Estimate();
            double east = estimate.Estimate(mass, new AscentTarget(200000, 28.5 * MathD.DegreesToRadians), TestVehicles.Cape).Reserve;
            double polar = estimate.Estimate(mass, new AscentTarget(200000, 90 * MathD.DegreesToRadians), TestVehicles.Cape).Reserve;
            double rotation = 2 * System.Math.PI * TestBodies.EarthRadius / TestBodies.EarthSiderealDay * System.Math.Cos(28.5 * MathD.DegreesToRadians);
            Assert.That(rotation, Is.EqualTo(408.7).Within(0.1));
            Assert.That(east - polar, Is.EqualTo(rotation).Within(20));
            Assert.That(east - polar, Is.GreaterThan(rotation), "a slower start also holds altitude longer");

            double high = estimate.Estimate(mass, new AscentTarget(400000, 28.5 * MathD.DegreesToRadians), TestVehicles.Cape).Reserve;
            double mu = TestBodies.EarthMu, r = TestBodies.EarthRadius;
            double climb = System.Math.Sqrt(mu * (2 / r - 1 / (r + 400000))) - System.Math.Sqrt(mu * (2 / r - 1 / (r + 200000)));
            Assert.That(climb, Is.EqualTo(110.6).Within(0.5));
            Assert.That(east - high, Is.EqualTo(climb).Within(20));

            Assert.That(estimate.Estimate(mass, new AscentTarget(200000, 10 * MathD.DegreesToRadians), TestVehicles.Cape).Verdict, Is.EqualTo(SheetVerdict.OrbitNotReachable));
            SheetEstimateResult heavy = estimate.Estimate(mass.WithPayload(mass.PayloadMass + 300000), TestSheets.LowOrbit, TestVehicles.Cape);
            Assert.That(heavy.Verdict, Is.EqualTo(SheetVerdict.DoesNotLiftOff));
            Assert.That(heavy.Reason, Does.StartWith("does not lift off (thrust-to-weight 0."));
        }
    }
}

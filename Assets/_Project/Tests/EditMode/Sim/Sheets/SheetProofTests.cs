using System;
using System.Threading;
using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Proving;
using Spatium.Core.Sheets;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Core.Support.Sheets;

namespace Spatium.Tests.EditMode.Sim.Sheets
{
    /// <summary>
    /// A sheet's vehicle in flight (S7 T4), on a representative handful of the spike's designs. On the stock parts a 9 m rocket breaks at
    /// its payload joints — under 38 t as it accelerates, under 134 t or (with a 3.7 m third stage) 106 t on the pad. With structure sized
    /// to its load, LV-1's class, a three-stage 3.7 m rocket (whose stock interstage failed) and the 9 m rocket are each proven to orbit
    /// with every joint under its limit, and carry what the hall estimate said within a tenth. The proofs fly the program the full trim
    /// chose for the design (<see cref="SpikeDesigns.Proven"/>) and its neighbours; the whole grid on all 49 is the LongRun
    /// <see cref="SheetEstimateMissionTests"/>.
    /// </summary>
    public sealed class SheetProofTests
    {
        static int Threads => System.Math.Max(1, Environment.ProcessorCount - 1);

        static AscentRunner Runner => new AscentRunner(TestSimulation.EarthFactory());

        /// <summary>The recorded setting and the kicks either side of it (the seed first, as always).</summary>
        static AscentTrimSettings Around(SpikeDesigns.ProofRecord proof) => new AscentTrimSettings(AscentMission.Lv1Parameters, new[] { proof.PitchOverSpeed },
            new[] { (proof.KickDegrees - 1.5) * MathD.DegreesToRadians, proof.KickDegrees * MathD.DegreesToRadians, (proof.KickDegrees + 1.5) * MathD.DegreesToRadians },
            new[] { proof.MaxDynamicPressure }, proof.PitchOverSpeed, proof.MaxDynamicPressure,
            AscentTrimSettings.Default(AscentMission.Lv1Parameters, 1).WeakStageThrustToWeight, Threads, AscentFlight.DefaultTimeLimit);

        [TestCase(30, 80.0)]
        [TestCase(38, 1.0)]
        [TestCase(46, 1.0)]
        public void On_the_stock_parts_a_heavy_design_breaks_at_a_joint(int index, double within)
        {
            SpikeDesigns.ProofRecord proof = SpikeDesigns.ProofOf(index);
            var program = AscentMission.Lv1Parameters.WithOpenLoop(proof.PitchOverSpeed, proof.KickDegrees * MathD.DegreesToRadians, proof.MaxDynamicPressure);
            AscentOutcome outcome = Runner.Fly(new AscentFlight(TestSheets.BuildStock(SpikeDesigns.Get(index).Design).AsDrawn, TestVehicles.Cape, program, EngineOutPlan.None),
                CancellationToken.None);
            TestContext.WriteLine(outcome.ToString());
            Assert.That(outcome.Kind, Is.EqualTo(AscentOutcomeKind.BrokeUp), outcome.Reason);
            Assert.That(outcome.Break.Value.Component, Is.EqualTo(Spatium.Core.Structure.LoadComponent.Compression));
            Assert.That(outcome.Break.Value.Time, Is.LessThan(within), "in compression under its own weight and thrust: on the pad, or as the booster's acceleration builds");
        }

        [TestCase(7)]
        [TestCase(25)]
        [TestCase(30)]
        public void Sized_to_its_load_it_is_proven_to_orbit_with_the_payload_the_estimate_gave(int index)
        {
            SpikeDesigns.Entry e = SpikeDesigns.Get(index);
            SheetVehicle vehicle = TestSheets.Build(e.Design);
            SheetEstimateResult estimate = TestSheets.Estimate().Estimate(vehicle.Mass, TestSheets.LowOrbit, TestVehicles.Cape);
            AscentTrimSettings settings = Around(SpikeDesigns.ProofOf(index));
            AscentRunner runner = Runner;
            var proof = new FlightProof(new AscentTrim(runner, new PadReadout(TestSimulation.EarthFactory()), settings), runner, settings);
            ProofResult result = proof.Prove(vehicle, TestSheets.LowOrbit, new ProofOptions(TestVehicles.Cape, null, 0.02, 4), CancellationToken.None).GetAwaiter().GetResult();
            TestContext.WriteLine(result.ToString());
            TestContext.WriteLine($"estimate: {estimate.Reason}; payload {estimate.Payload / 1000:F2} t");

            Assert.That(estimate.Flies, Is.True, estimate.Reason);
            Assert.That(result.DesignTrim.Flies, Is.True, result.Reason);
            Assert.That(result.DesignFlight.MaxUtilisation, Is.LessThan(1 / 1.4 + 0.01), $"every joint under its design limit at the design payload ({result.DesignFlight.WorstJoint})");
            Assert.That(result.PayloadFlight.MaxUtilisation, Is.LessThan(1.0), "and holding at the proven payload");
            Assert.That(result.Payload, Is.EqualTo(estimate.Payload).Within(0.10 * result.Payload));
            Assert.That(result.Payload, Is.EqualTo(SpikeDesigns.ProofOf(index).Payload).Within(0.03 * result.Payload), "the recorded proof (the full grid's)");
        }
    }
}

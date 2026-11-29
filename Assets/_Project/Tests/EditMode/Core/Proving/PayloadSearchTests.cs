using NUnit.Framework;
using Spatium.Core.Proving;

namespace Spatium.Tests.EditMode.Core.Proving
{
    /// <summary>
    /// The payload search (S7 T1) against the rocket equation on a synthetic upper stage: m_i = 60 t + P at ignition, m_b = 16 t + P at burnout,
    /// v_e = 3560 m/s (the spike's design #4's 6 m upper stage), orbit needing 4000 m/s of it. Δv left f(P) = v_e ln((m_i)/(m_b)) − need, so the
    /// root is analytic: (60 t + P)/(16 t + P) = R = e^(need/v_e), P* = (60 t − 16 t·R)/(R − 1).
    /// </summary>
    public sealed class PayloadSearchTests
    {
        const double Ignition = 60000, Burnout = 16000, ExhaustVelocity = 3560, Need = 4000;

        static double Root => (Ignition - Burnout * System.Math.Exp(Need / ExhaustVelocity)) / (System.Math.Exp(Need / ExhaustVelocity) - 1);

        /// <summary>The rocket equation's Δv left with payload P, less a lower-stage cost per kg (0: the upper stage alone).</summary>
        sealed class Stage : IPayloadTrials
        {
            readonly double _lowerCost;

            public Stage(double lowerCost)
            {
                _lowerCost = lowerCost;
            }

            public int Flights { get; private set; }

            public PayloadTrial Fly(double payload)
            {
                Flights++;
                double left = ExhaustVelocity * System.Math.Log((Ignition + payload) / (Burnout + payload)) - Need - _lowerCost * payload;
                return new PayloadTrial(payload, left >= 0, left, Ignition + payload, Burnout + payload, ExhaustVelocity);
            }
        }

        [Test]
        public void On_the_upper_stage_alone_the_rocket_equation_step_lands_on_the_root()
        {
            var stage = new Stage(0);
            PayloadSearchResult result = PayloadSearch.Run(stage, 2000, 0.01, 8);
            Assert.That(Root, Is.EqualTo(5195).Within(5), "the analytic root (test arithmetic)");
            Assert.That(result.Best.Payload, Is.EqualTo(Root).Within(1e-6 * Root));
            Assert.That(stage.Flights, Is.EqualTo(2), "the start, then one step onto the root");
        }

        /// <summary>With the lower stages paying 25 m/s per tonne too, the first step overshoots; secant and bisection land within 1 % below the root.</summary>
        [Test]
        public void With_a_lower_stage_cost_the_search_lands_within_the_tolerance_below_the_root()
        {
            const double cost = 0.025;
            double low = 0, high = Root;
            for (int i = 0; i < 200; i++)
            {
                double mid = 0.5 * (low + high);
                double left = ExhaustVelocity * System.Math.Log((Ignition + mid) / (Burnout + mid)) - Need - cost * mid;
                if (left >= 0) low = mid; else high = mid;
            }

            var stage = new Stage(cost);
            PayloadSearchResult result = PayloadSearch.Run(stage, 2000, 0.01, 8);
            Assert.That(result.Best.Reached, Is.True);
            Assert.That(result.Best.Payload, Is.LessThanOrEqualTo(low + 1e-6));
            Assert.That(result.Best.Payload, Is.GreaterThan(0.99 * low));
            Assert.That(stage.Flights, Is.LessThanOrEqualTo(6));
        }

        [Test]
        public void A_start_that_does_not_reach_orbit_is_halved_until_one_does()
        {
            var stage = new Stage(0);
            PayloadSearchResult result = PayloadSearch.Run(stage, 4 * Root, 0.01, 8);
            Assert.That(result.Trials[0].Reached, Is.False);
            Assert.That(result.Best.Reached, Is.True);
            Assert.That(result.Best.Payload, Is.EqualTo(Root).Within(0.01 * Root));
        }
    }
}

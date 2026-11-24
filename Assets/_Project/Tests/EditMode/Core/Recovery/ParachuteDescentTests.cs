using NUnit.Framework;
using Spatium.Core.Recovery;

namespace Spatium.Tests.EditMode.Core.Recovery
{
    /// <summary>
    /// UX gate S6 re-run C2 (c): the splashdown estimate under the mains from the chute model — the equilibrium sink rate √(2mg/(ρ·C_D·A)) and the
    /// time down through air denser below, against the closed form and an independent quadrature.
    /// </summary>
    public sealed class ParachuteDescentTests
    {
        const double Mass = 5500.0, Gravity = 9.80665, DragArea = 1100.0;

        [Test]
        public void TheEquilibriumSinkRateBalancesWeightAndDrag()
        {
            // Sea level (1.225 kg/m³): √(2·5500·9.80665 / (1.225·1100)) = 8.9473 m/s.
            double v = ParachuteDescent.EquilibriumSinkRate(Mass, Gravity, 1.225, DragArea);
            Assert.That(v, Is.EqualTo(System.Math.Sqrt(2 * Mass * Gravity / (1.225 * DragArea))).Within(1e-12));
            Assert.That(v, Is.EqualTo(8.9473).Within(1e-4));
            // Uniform air: height over that rate.
            Assert.That(ParachuteDescent.TimeToGround(3000.0, Mass, Gravity, DragArea, 1.225, 1.225), Is.EqualTo(3000.0 / v).Within(1e-9));
        }

        [Test]
        public void TheTimeDownIntegratesTheRateThroughDenserAir()
        {
            // From 3 km (0.9093 kg/m³) to the sea (1.225): exponential air between; a 100 000-step midpoint quadrature of dz / v(ρ(z)).
            const double height = 3000.0, here = 0.9093, ground = 1.225;
            double scale = height / System.Math.Log(ground / here);
            double sum = 0;
            const int steps = 100_000;
            for (int i = 0; i < steps; i++)
            {
                double z = (i + 0.5) * height / steps;
                sum += height / steps / ParachuteDescent.EquilibriumSinkRate(Mass, Gravity, here * System.Math.Exp(z / scale), DragArea);
            }

            double time = ParachuteDescent.TimeToGround(height, Mass, Gravity, DragArea, here, ground);
            Assert.That(time, Is.EqualTo(sum).Within(1e-6 * sum));
            Assert.That(time, Is.GreaterThan(height / ParachuteDescent.EquilibriumSinkRate(Mass, Gravity, here, DragArea)), "slower lower down");
        }
    }
}

using NUnit.Framework;
using Spatium.Core.Flight;

namespace Spatium.Tests.EditMode.Core.Flight
{
    /// <summary>The derived pitch kick (<see cref="AscentKick.Derived"/>): the squared excess-T/W share, held within its bounds.</summary>
    public sealed class AscentKickTests
    {
        const double Kick = 7.0;
        const double Reference = 1.44;

        [Test]
        public void At_the_reference_thrust_to_weight_the_kick_is_the_default() =>
            Assert.That(AscentKick.Derived(Kick, Reference, Reference), Is.EqualTo(Kick).Within(1e-12));

        [Test]
        public void Between_the_bounds_the_kick_scales_with_the_squared_excess()
        {
            double share = (1.32 - 1) / (Reference - 1);
            Assert.That(AscentKick.Derived(Kick, Reference, 1.32), Is.EqualTo(Kick * share * share).Within(1e-12));
        }

        [TestCase(0.8)]
        [TestCase(1.0)]
        [TestCase(1.05)]
        public void A_thrust_to_weight_at_or_below_one_or_barely_above_gets_the_minimum_share(double thrustToWeight) =>
            Assert.That(AscentKick.Derived(Kick, Reference, thrustToWeight), Is.EqualTo(Kick * AscentKick.MinShare).Within(1e-12));

        [TestCase(2.5)]
        [TestCase(50.0)]
        public void A_thrust_to_weight_far_above_the_reference_gets_the_maximum_share(double thrustToWeight) =>
            Assert.That(AscentKick.Derived(Kick, Reference, thrustToWeight), Is.EqualTo(Kick * AscentKick.MaxShare).Within(1e-12));

        [Test]
        public void An_unknown_thrust_to_weight_keeps_the_default() =>
            Assert.That(AscentKick.Derived(Kick, Reference, double.NaN), Is.EqualTo(Kick));
    }
}

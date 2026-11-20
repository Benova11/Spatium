using NUnit.Framework;
using Spatium.Core.Random;

namespace Spatium.Tests.EditMode.Core
{
    public sealed class Pcg32Tests
    {
        [Test]
        public void Matches_the_reference_implementation()
        {
            // pcg32_srandom_r(42, 54) from the PCG reference demo. If this fails the generator is not
            // PCG32 any more and every saved game's future differs from its past.
            var rng = new Pcg32(42UL, 54UL);

            Assert.That(rng.NextUInt(), Is.EqualTo(0xa15c02b7u));
            Assert.That(rng.NextUInt(), Is.EqualTo(0x7b47f409u));
            Assert.That(rng.NextUInt(), Is.EqualTo(0xba1d3330u));
            Assert.That(rng.NextUInt(), Is.EqualTo(0x83d2f293u));
            Assert.That(rng.NextUInt(), Is.EqualTo(0xbfa4784bu));
            Assert.That(rng.NextUInt(), Is.EqualTo(0xcbed606eu));
        }

        [Test]
        public void A_restored_state_continues_the_sequence()
        {
            var original = new Pcg32(1UL, 2UL);
            for (var i = 0; i < 10; i++)
            {
                original.NextUInt();
            }

            var copy = new Pcg32(original.Export());

            for (var i = 0; i < 32; i++)
            {
                Assert.That(copy.NextUInt(), Is.EqualTo(original.NextUInt()));
            }
        }

        [Test]
        public void Rejects_a_state_that_was_never_a_PCG_stream()
        {
            var bogus = new Pcg32State { State = 5UL, Increment = 4UL };

            Assert.Throws<System.ArgumentException>(() => new Pcg32(in bogus));
        }

        [Test]
        public void Bounded_draws_stay_inside_their_range()
        {
            var rng = new Pcg32(99UL, 1UL);

            for (var i = 0; i < 1000; i++)
            {
                Assert.That(rng.NextInt(7), Is.InRange(0, 6));
                Assert.That(rng.NextInt(-3, 3), Is.InRange(-3, 2));
                Assert.That(rng.NextDouble(), Is.GreaterThanOrEqualTo(0d).And.LessThan(1d));
                Assert.That(rng.NextFloat(), Is.GreaterThanOrEqualTo(0f).And.LessThan(1f));
            }

            Assert.That(rng.Chance(0f), Is.False);
            Assert.That(rng.Chance(1f), Is.True);
        }
    }
}

using NUnit.Framework;
using Spatium.Core.Random;

namespace Spatium.Tests.EditMode.Core
{
    public sealed class RandomStreamsTests
    {
        [Test]
        public void Same_seed_and_name_give_the_same_sequence()
        {
            var a = new RandomStreams(42).Get("terrain");
            var b = new RandomStreams(42).Get("terrain");

            for (var i = 0; i < 16; i++)
            {
                Assert.That(a.NextUInt(), Is.EqualTo(b.NextUInt()));
            }
        }

        [Test]
        public void Draws_on_one_stream_never_shift_another()
        {
            var quiet = new RandomStreams(7);
            var busy = new RandomStreams(7);

            for (var i = 0; i < 100; i++)
            {
                busy.Get("scatter").NextUInt();
            }

            Assert.That(busy.Get("terrain").NextUInt(), Is.EqualTo(quiet.Get("terrain").NextUInt()));
        }

        [Test]
        public void Different_names_and_seeds_give_different_sequences()
        {
            var streams = new RandomStreams(3);
            var terrain = streams.Get("terrain");
            var scatter = streams.Get("scatter");
            var otherSeed = new RandomStreams(4).Get("terrain");

            var a = new uint[8];
            var b = new uint[8];
            var c = new uint[8];
            for (var i = 0; i < 8; i++)
            {
                a[i] = terrain.NextUInt();
                b[i] = scatter.NextUInt();
                c[i] = otherSeed.NextUInt();
            }

            Assert.That(a, Is.Not.EqualTo(b));
            Assert.That(a, Is.Not.EqualTo(c));
        }

        [Test]
        public void Derived_seeds_are_stable_constants()
        {
            // Pinned literals, so a change to the hash cannot silently reshuffle every saved game.
            Assert.That(RandomStreams.DeriveSeed(0, "terrain"), Is.EqualTo(1960560654));
            Assert.That(RandomStreams.DeriveSeed(42, "scatter"), Is.EqualTo(652734003));
            Assert.That(RandomStreams.DeriveSeed(1, "terrain"), Is.Not.EqualTo(RandomStreams.DeriveSeed(2, "terrain")));
            Assert.That(RandomStreams.DeriveSeed(1, "terrain"), Is.Not.EqualTo(RandomStreams.DeriveSeed(1, "scatter")));
        }

        [Test]
        public void Export_lists_touched_streams_sorted_by_name()
        {
            var streams = new RandomStreams(9);
            streams.Get("terrain").NextUInt();
            streams.Get("scatter").NextUInt();

            var state = streams.Export();

            Assert.That(state.Seed, Is.EqualTo(9));
            Assert.That(state.Streams.Length, Is.EqualTo(2));
            Assert.That(state.Streams[0].Name, Is.EqualTo("scatter"));
            Assert.That(state.Streams[1].Name, Is.EqualTo("terrain"));
        }

        [Test]
        public void Restored_streams_continue_the_exact_sequence()
        {
            var original = new RandomStreams(11);
            var terrain = original.Get("terrain");
            for (var i = 0; i < 37; i++)
            {
                terrain.NextUInt();
            }

            var restored = RandomStreams.Restore(original.Export());

            Assert.That(restored.Seed, Is.EqualTo(11));
            for (var i = 0; i < 16; i++)
            {
                Assert.That(restored.Get("terrain").NextUInt(), Is.EqualTo(terrain.NextUInt()));
            }

            // A stream not touched before the save derives from the seed exactly as it would have.
            Assert.That(restored.Get("scatter").NextUInt(), Is.EqualTo(new RandomStreams(11).Get("scatter").NextUInt()));
        }

        [Test]
        public void Import_resets_a_live_stream_the_save_does_not_list()
        {
            var streams = new RandomStreams(11);
            streams.Get("terrain").NextUInt();
            var saved = streams.Export();

            var scatter = streams.Get("scatter"); // handed out and advanced after the save
            scatter.NextUInt();
            streams.Import(in saved);

            Assert.That(scatter.NextUInt(), Is.EqualTo(new RandomStreams(11).Get("scatter").NextUInt()));
        }
    }
}

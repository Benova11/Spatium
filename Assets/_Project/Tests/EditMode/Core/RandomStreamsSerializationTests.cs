using Newtonsoft.Json;
using NUnit.Framework;
using Spatium.Core.Random;

namespace Spatium.Tests.EditMode.Core
{
    /// <summary>
    /// Rules Sec.11.5: the PRNG state must survive the save layer. Core does not reference Newtonsoft, so the
    /// round-trip is proven here, through the same serializer the save service will use.
    /// </summary>
    public sealed class RandomStreamsSerializationTests
    {
        [Test]
        public void Streams_state_round_trips_through_Newtonsoft_and_continues_the_sequence()
        {
            var original = new RandomStreams(2026);
            var terrain = original.Get("terrain");
            var scatter = original.Get("scatter");
            for (var i = 0; i < 100; i++)
            {
                terrain.NextUInt();
                scatter.NextFloat();
            }

            var json = JsonConvert.SerializeObject(original.Export());
            var restored = RandomStreams.Restore(JsonConvert.DeserializeObject<RandomStreamsState>(json));

            for (var i = 0; i < 64; i++)
            {
                Assert.That(restored.Get("terrain").NextUInt(), Is.EqualTo(terrain.NextUInt()));
                Assert.That(restored.Get("scatter").NextFloat(), Is.EqualTo(scatter.NextFloat()));
            }
        }

        [Test]
        public void Full_64_bit_words_survive_the_round_trip()
        {
            // Both words of a PCG stream use the whole ulong range; a serializer that squeezed them
            // through a signed long or a double would corrupt the top bits.
            var state = new Pcg32State { State = ulong.MaxValue - 12345UL, Increment = (ulong.MaxValue >> 1) | 1UL };

            var back = JsonConvert.DeserializeObject<Pcg32State>(JsonConvert.SerializeObject(state));

            Assert.That(back.State, Is.EqualTo(state.State));
            Assert.That(back.Increment, Is.EqualTo(state.Increment));
        }

        [Test]
        public void Import_restores_streams_already_handed_out_in_place()
        {
            // Phases capture their stream at construction; a loaded save must reach those same objects.
            var source = new RandomStreams(7);
            var sourceTerrain = source.Get("terrain");
            for (var i = 0; i < 50; i++) sourceTerrain.NextUInt();
            var saved = JsonConvert.DeserializeObject<RandomStreamsState>(JsonConvert.SerializeObject(source.Export()));

            var live = new RandomStreams(7);
            var captured = live.Get("terrain");
            captured.NextUInt();
            ((IRandomStreamsSnapshot)live).Import(in saved);

            for (var i = 0; i < 32; i++)
            {
                Assert.That(captured.NextUInt(), Is.EqualTo(sourceTerrain.NextUInt()));
            }
        }

        [Test]
        public void Import_rejects_a_seed_mismatch()
        {
            var saved = new RandomStreams(1).Export();
            Assert.Throws<System.ArgumentException>(() => ((IRandomStreamsSnapshot)new RandomStreams(2)).Import(in saved));
        }

        [Test]
        public void Exported_state_is_identical_json_regardless_of_touch_order()
        {
            var a = new RandomStreams(5);
            a.Get("terrain");
            a.Get("scatter");
            var b = new RandomStreams(5);
            b.Get("scatter");
            b.Get("terrain");

            Assert.That(JsonConvert.SerializeObject(a.Export()), Is.EqualTo(JsonConvert.SerializeObject(b.Export())));
        }
    }
}

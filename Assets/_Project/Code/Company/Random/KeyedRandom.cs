namespace Spatium.Company.Random
{
    /// <summary>A sequence of uniform numbers in [0, 1). One per draw site; never shared across systems.</summary>
    public interface IRandomSequence
    {
        double Next();
    }

    /// <summary>
    /// Keyed, seeded randomness for the company game: the same seed and key always give the same sequence, so a repeat of
    /// the same decisions repeats the same outcomes (rules Sec.11.5). Nothing here reads a clock or <c>System.Random</c>.
    /// </summary>
    public interface IKeyedRandom
    {
        /// <summary>The 32-bit seed of the stream named <paramref name="key"/> in the game seeded by <paramref name="seed"/>.</summary>
        uint SeedOf(string seed, string key);

        /// <summary>A fresh sequence from a 32-bit seed.</summary>
        IRandomSequence Sequence(uint seed);
    }

    /// <summary>
    /// The paper game's generator, ported bit for bit (<c>tools/paper/year-one.html</c>: <c>hashStr</c>, <c>mulberry</c>,
    /// <c>rngFor</c>): the stream seed is FNV-1a 32 over the UTF-16 code units of <c>seed + "|" + key</c>, and the sequence is
    /// Mulberry32. Kept identical so a paper seed and a Company seed draw the same numbers.
    /// </summary>
    public sealed class KeyedRandom : IKeyedRandom
    {
        const uint FnvOffset = 2166136261u, FnvPrime = 16777619u;

        public uint SeedOf(string seed, string key)
        {
            var text = (seed ?? string.Empty) + "|" + (key ?? string.Empty);
            var h = FnvOffset;
            unchecked
            {
                for (var i = 0; i < text.Length; i++)
                {
                    h ^= text[i];
                    h *= FnvPrime;
                }
            }
            return h;
        }

        public IRandomSequence Sequence(uint seed) => new Mulberry32(seed);
    }

    /// <summary>Mulberry32: a 32-bit state, one add and two multiply-xorshift rounds per draw.</summary>
    public sealed class Mulberry32 : IRandomSequence
    {
        uint _state;

        public Mulberry32(uint seed)
        {
            _state = seed;
        }

        public double Next()
        {
            unchecked
            {
                _state += 0x6D2B79F5u;
                var t = (_state ^ (_state >> 15)) * (_state | 1u);
                t = (t + (t ^ (t >> 7)) * (t | 61u)) ^ t;
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }
    }
}

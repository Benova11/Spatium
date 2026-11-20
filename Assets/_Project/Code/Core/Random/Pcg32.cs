using System;

namespace Spatium.Core.Random
{
    /// <summary>
    /// PCG32 (O'Neill, XSH-RR 64/32): a 64-bit LCG with a 32-bit output permutation. Chosen over
    /// <see cref="System.Random"/> because its whole state is two words that save and restore exactly,
    /// and its output is identical on every runtime and platform (rules Sec.11.5). Each named stream has
    /// its own odd increment, so streams never share a sequence.
    /// </summary>
    public sealed class Pcg32 : IRandomStream
    {
        const ulong Multiplier = 6364136223846793005UL;
        const double Bits53ToUnitDouble = 1.0 / 9007199254740992.0;
        const float Upper24BitsToUnitFloat = 1.0f / 16777216.0f;

        Pcg32State _state;

        /// <summary>A fresh stream, seeded the reference way (pcg32_srandom_r).</summary>
        public Pcg32(ulong seed, ulong sequence)
        {
            _state.State = 0UL;
            _state.Increment = (sequence << 1) | 1UL;
            NextUInt();
            _state.State = unchecked(_state.State + seed);
            NextUInt();
        }

        /// <summary>Resumes a stream exactly where an exported state left it.</summary>
        public Pcg32(in Pcg32State state)
        {
            if ((state.Increment & 1UL) == 0UL)
            {
                throw new ArgumentException("A PCG32 increment must be odd; this state was not produced by Pcg32.", nameof(state));
            }

            _state = state;
        }

        public Pcg32State Export() => _state;

        /// <summary>Overwrites this stream's state in place (a loaded save resumes the exact sequence).</summary>
        public void Restore(in Pcg32State state)
        {
            if ((state.Increment & 1UL) == 0UL)
            {
                throw new ArgumentException("A PCG32 increment must be odd; this state was not produced by Pcg32.", nameof(state));
            }

            _state = state;
        }

        public uint NextUInt()
        {
            unchecked
            {
                var old = _state.State;
                _state.State = old * Multiplier + _state.Increment;
                var xorShifted = (uint)(((old >> 18) ^ old) >> 27);
                var rotation = (int)(old >> 59);
                return (xorShifted >> rotation) | (xorShifted << ((-rotation) & 31));
            }
        }

        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "The bound must be positive.");
            }

            // Rejection sampling: discard the sliver of the 32-bit range that would bias the modulo.
            var bound = (uint)maxExclusive;
            var threshold = unchecked(0u - bound) % bound;
            while (true)
            {
                var draw = NextUInt();
                if (draw >= threshold)
                {
                    return (int)(draw % bound);
                }
            }
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "The range must not be empty.");
            }

            var span = (long)maxExclusive - minInclusive;
            if (span > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "The range must fit in an int.");
            }

            return minInclusive + NextInt((int)span);
        }

        /// <summary>Uniform in [0, 1) with the full 53 bits of a double's mantissa (two draws).</summary>
        public double NextDouble()
        {
            var high = (ulong)(NextUInt() >> 5); // 27 bits
            var low = (ulong)(NextUInt() >> 6);  // 26 bits
            return ((high << 26) | low) * Bits53ToUnitDouble;
        }

        public float NextFloat() => (NextUInt() >> 8) * Upper24BitsToUnitFloat;

        public bool Chance(float probability) => NextFloat() < probability;
    }
}

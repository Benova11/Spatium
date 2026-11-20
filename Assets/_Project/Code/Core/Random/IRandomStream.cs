namespace Spatium.Core.Random
{
    /// <summary>One deterministic random stream. Every draw advances it; its state is saveable.</summary>
    public interface IRandomStream
    {
        /// <summary>A uniformly distributed 32-bit value.</summary>
        uint NextUInt();

        /// <summary>A uniformly distributed integer in [0, <paramref name="maxExclusive"/>), unbiased.</summary>
        int NextInt(int maxExclusive);

        /// <summary>A uniformly distributed integer in [<paramref name="minInclusive"/>, <paramref name="maxExclusive"/>).</summary>
        int NextInt(int minInclusive, int maxExclusive);

        /// <summary>A uniformly distributed double in [0, 1).</summary>
        double NextDouble();

        /// <summary>A uniformly distributed float in [0, 1).</summary>
        float NextFloat();

        /// <summary>True with the given probability in [0, 1].</summary>
        bool Chance(float probability);

        /// <summary>The stream's current state, for saving.</summary>
        Pcg32State Export();
    }
}

namespace Spatium.Core.Random
{
    /// <summary>One named stream's saved state.</summary>
    public struct RandomStreamEntry
    {
        public string Name;
        public Pcg32State State;
    }

    /// <summary>
    /// Everything needed to rebuild a <see cref="RandomStreams"/> mid-sequence: the root seed and every
    /// stream touched so far (sorted by name, so two equal sets serialize identically). Plain public
    /// fields; the save layer serializes it with whatever it likes.
    /// </summary>
    public struct RandomStreamsState
    {
        public int Seed;
        public RandomStreamEntry[] Streams;
    }
}

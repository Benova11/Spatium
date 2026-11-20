namespace Spatium.Core.Random
{
    /// <summary>Hands out a named, deterministic random stream per system.</summary>
    public interface IRandomStreams
    {
        int Seed { get; }

        IRandomStream Get(string name);
    }

    /// <summary>
    /// The save layer's view of the streams: export every stream's state in one record, and import one
    /// <b>in place</b>, so phases that captured their stream at construction continue the saved sequence.
    /// </summary>
    public interface IRandomStreamsSnapshot
    {
        RandomStreamsState Export();

        /// <summary>Overwrites every live stream's state from <paramref name="state"/>; the seed must match.</summary>
        void Import(in RandomStreamsState state);

        /// <summary>
        /// Re-keys the whole set to <paramref name="seed"/> <b>in place</b>: every stream already handed out
        /// restarts at the sequence it would have derived from that seed. The session calls it once, when it
        /// learns the save's seed (a new game, or a save about to be <see cref="Import"/>ed), because the
        /// phases captured their streams before any save was read.
        /// </summary>
        void Reseed(int seed);
    }
}

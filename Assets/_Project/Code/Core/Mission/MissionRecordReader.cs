using Spatium.Core.Simulation;

namespace Spatium.Core.Mission
{
    /// <summary>The mission record for the engine side to read (UX return-and-entry §10.4): the live record — read it, never write it.</summary>
    public interface IMissionRecordReader
    {
        MissionRecord Record { get; }
    }

    /// <summary>The reference <see cref="IMissionRecordReader"/>: the universe state's record (it follows a checkpoint restore).</summary>
    public sealed class MissionRecordReader : IMissionRecordReader
    {
        readonly UniverseState _universe;

        public MissionRecordReader(UniverseState universe)
        {
            _universe = universe;
        }

        public MissionRecord Record => _universe.Mission;
    }
}

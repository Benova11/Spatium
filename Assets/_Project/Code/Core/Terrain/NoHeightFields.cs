using Spatium.Core.Bodies;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// The <see cref="IHeightFieldRegistry"/> of a world that stages no height fields (Null Object): nothing is ever staged, so
    /// <see cref="HeightFieldCommitPhase"/> runs and commits nothing. A field registered here is not kept — a world that wants fields
    /// applied in the step is given its real registry.
    /// </summary>
    public sealed class NoHeightFields : IHeightFieldRegistry
    {
        public static readonly NoHeightFields Instance = new NoHeightFields();

        NoHeightFields()
        {
        }

        public int StagedCount => 0;

        public void Register(BodyId body, BodyHeightField field)
        {
        }

        public BodyId StagedBody(int index, out BodyHeightField field)
        {
            throw new System.ArgumentOutOfRangeException(nameof(index), "No height field is staged.");
        }

        public void CommitStaged(BodyId body)
        {
        }
    }
}

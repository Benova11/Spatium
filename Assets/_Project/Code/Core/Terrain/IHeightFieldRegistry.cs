using Spatium.Core.Bodies;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// The writer side of <see cref="IHeightFieldSource"/>. A field arrives when its asynchronous load completes — a moment set by
    /// load speed, not by simulation state — so it is <b>staged</b>, never applied mid-step: the ground changes only when the
    /// simulation commits it, on a step boundary and only while no free vehicle on that body is near its surface (landed ones are re-seated)
    /// (<see cref="HeightFieldCommitPhase"/>), or at session start before the first step (<see cref="CommitStaged"/>).
    /// </summary>
    public interface IHeightFieldRegistry
    {
        /// <summary>Stages (or replaces the staged) height field of <paramref name="body"/>; <see cref="IHeightFieldSource"/> answers with it once committed.</summary>
        void Register(BodyId body, BodyHeightField field);

        /// <summary>How many bodies have a staged field waiting.</summary>
        int StagedCount { get; }

        /// <summary>The <paramref name="index"/>-th waiting body (in the order staged) and its field.</summary>
        BodyId StagedBody(int index, out BodyHeightField field);

        /// <summary>Applies <paramref name="body"/>'s staged field (no-op without one). Callers: the commit phase, and session start before the first step.</summary>
        void CommitStaged(BodyId body);
    }
}

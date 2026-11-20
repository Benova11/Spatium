using Spatium.Core.Math;

namespace Spatium.Core.Assembly
{
    /// <summary>A point of the CoM track: the vehicle's centre of mass at a propulsive stage's burnout (UX <c>com_track[]</c>).</summary>
    public readonly struct CentreAtStage
    {
        public CentreAtStage(int stageIndex, Vector3d position)
        {
            StageIndex = stageIndex;
            Position = position;
        }

        public int StageIndex { get; }
        /// <summary>Vehicle frame, m.</summary>
        public Vector3d Position { get; }
    }
}

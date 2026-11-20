using System.Collections.Generic;

namespace Spatium.Core.Prediction
{
    /// <summary>A predicted trajectory: consecutive patches in time order, each starting where the last ended.</summary>
    public sealed class TrajectoryPrediction
    {
        readonly TrajectoryPatch[] _patches;

        public TrajectoryPrediction(IReadOnlyList<TrajectoryPatch> patches)
        {
            _patches = new TrajectoryPatch[patches.Count];
            for (int i = 0; i < _patches.Length; i++)
            {
                _patches[i] = patches[i];
            }
        }

        /// <summary>The patches in time order.</summary>
        public IReadOnlyList<TrajectoryPatch> Patches => _patches;
    }
}

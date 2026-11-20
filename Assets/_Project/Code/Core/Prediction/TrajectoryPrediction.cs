using System.Collections.Generic;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// A predicted trajectory: consecutive patches in time order, each starting where the last ended. Owned by the caller
    /// of <see cref="ITrajectoryPredictor.Predict(Bodies.BodyId, Orbits.StateVector, double, int, double, TrajectoryPrediction)"/>,
    /// which refills it (capacity kept, no allocation once warm).
    /// </summary>
    public sealed class TrajectoryPrediction
    {
        readonly List<TrajectoryPatch> _patches;

        public TrajectoryPrediction()
        {
            _patches = new List<TrajectoryPatch>();
        }

        public TrajectoryPrediction(IReadOnlyList<TrajectoryPatch> patches)
        {
            _patches = new List<TrajectoryPatch>(patches.Count);
            for (int i = 0; i < patches.Count; i++)
            {
                _patches.Add(patches[i]);
            }
        }

        /// <summary>The patches in time order.</summary>
        public IReadOnlyList<TrajectoryPatch> Patches => _patches;

        /// <summary>Empties the prediction for refilling (capacity kept).</summary>
        internal void Clear() => _patches.Clear();

        internal void Add(in TrajectoryPatch patch) => _patches.Add(patch);
    }
}

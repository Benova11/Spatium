using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// Predicts a coasting trajectory as a chain of patches, through planned manoeuvres. Model-agnostic. The returned
    /// prediction may be reused by the next call: read (or copy) it before predicting again.
    /// </summary>
    public interface ITrajectoryPredictor
    {
        /// <summary>
        /// The trajectory from <paramref name="state"/> (in <paramref name="referenceBody"/>'s frame) at
        /// <paramref name="time"/>, at most <paramref name="maxPatches"/> patches and <paramref name="horizon"/> seconds.
        /// </summary>
        TrajectoryPrediction Predict(BodyId referenceBody, StateVector state, double time, int maxPatches, double horizon);

        /// <summary>
        /// As <see cref="Predict(BodyId, StateVector, double, int, double)"/>, through <paramref name="nodes"/>
        /// (sorted by time; nodes before <paramref name="time"/> are ignored): each node ends a patch and the next
        /// begins with its delta-v applied.
        /// </summary>
        TrajectoryPrediction Predict(
            BodyId referenceBody, StateVector state, double time, int maxPatches, double horizon, IReadOnlyList<ManoeuvreNode> nodes);
    }
}

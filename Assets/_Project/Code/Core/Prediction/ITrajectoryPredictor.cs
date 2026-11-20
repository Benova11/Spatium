using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// Predicts a coasting trajectory as a chain of patches, through planned manoeuvres. Model-agnostic. The caller owns the
    /// result: it passes in the <see cref="TrajectoryPrediction"/> to fill (cleared first) and keeps it as long as it likes —
    /// reusing one per consumer keeps it allocation-free.
    /// </summary>
    public interface ITrajectoryPredictor
    {
        /// <summary>
        /// The trajectory from <paramref name="state"/> (in <paramref name="referenceBody"/>'s frame) at
        /// <paramref name="time"/>, at most <paramref name="maxPatches"/> patches and <paramref name="horizon"/> seconds, written
        /// into <paramref name="into"/>.
        /// </summary>
        void Predict(BodyId referenceBody, StateVector state, double time, int maxPatches, double horizon, TrajectoryPrediction into);

        /// <summary>
        /// As <see cref="Predict(BodyId, StateVector, double, int, double, TrajectoryPrediction)"/>, through <paramref name="nodes"/>
        /// (sorted by time; nodes before <paramref name="time"/> are ignored): each node ends a patch and the next
        /// begins with its delta-v applied.
        /// </summary>
        void Predict(
            BodyId referenceBody, StateVector state, double time, int maxPatches, double horizon, IReadOnlyList<ManoeuvreNode> nodes,
            TrajectoryPrediction into);
    }
}

using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// Predicts a coasting trajectory as a chain of conic patches with events, through planned manoeuvres. Model-agnostic
    /// (ADR-0013: built on <c>IGravityModel</c> only, never on "patched conics"). The caller owns the result: it passes in
    /// the <see cref="TrajectoryPrediction"/> to fill and keeps it as long as it likes — reusing one per consumer keeps it
    /// allocation-free <b>and</b> is the cache: patches before the first changed node are reused (brief §H a), and so is the
    /// first patch when the new start lies on the cached first conic (a vehicle on rails moving along it).
    /// <para>
    /// Termination: a patch ends at the earliest of the horizon, the next node, impact with the terrain, a reference change,
    /// or — with no node pending — one revolution of a bound orbit; the prediction ends at impact, a closed revolution, the
    /// horizon or the patch limit.
    /// </para>
    /// </summary>
    public interface ITrajectoryPredictor
    {
        /// <summary>
        /// The trajectory for <paramref name="request"/> through <paramref name="nodes"/> (sorted by time; nodes before the
        /// start are skipped and never reached): each reached node ends a patch and the next begins with its delta-v applied,
        /// in the basis of the node's <see cref="ManoeuvreNode.FrameBody"/>. Events: reference changes, closest approach to
        /// the request's target, periapsis/apoapsis passages (the first of each per patch), atmosphere entry, impact, nodes.
        /// </summary>
        void Predict(in PredictionRequest request, IReadOnlyList<ManoeuvreNode> nodes, TrajectoryPrediction into);

        /// <summary>
        /// The pre-M4 entry point: <see cref="Predict(in PredictionRequest, IReadOnlyList{ManoeuvreNode}, TrajectoryPrediction)"/>
        /// with no nodes, no target and fine precision.
        /// </summary>
        void Predict(BodyId referenceBody, StateVector state, double time, int maxPatches, double horizon, TrajectoryPrediction into);
    }
}

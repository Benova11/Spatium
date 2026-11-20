using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The reference <see cref="IManoeuvreAnchoring"/>. Predicts from now to the anchor time (at most
    /// <see cref="PredictionSettings.MaxPatchLimit"/> patches) through the plan's earlier nodes into its own prediction (the
    /// prefix cache), and reads the state on the patch covering the time. A bound orbit that closes before the time (the
    /// predictor stops after one revolution) is continued on its conic — it never leaves its body's region.
    /// </summary>
    public sealed class ManoeuvreAnchoring : IManoeuvreAnchoring
    {
        readonly UniverseState _universe;
        readonly ITrajectoryPredictor _predictor;
        readonly IOrbitMath _orbitMath;
        readonly IBodyCatalog _catalog;
        readonly PredictionSettings _settings;
        readonly TrajectoryPrediction _prediction = new TrajectoryPrediction();
        readonly List<ManoeuvreNode> _nodes = new List<ManoeuvreNode>();

        public ManoeuvreAnchoring(UniverseState universe, ITrajectoryPredictor predictor, IOrbitMath orbitMath, IBodyCatalog catalog, PredictionSettings settings)
        {
            _universe = universe;
            _predictor = predictor;
            _orbitMath = orbitMath;
            _catalog = catalog;
            _settings = settings;
        }

        public bool TryAnchor(VehicleId vehicle, FlightPlan plan, double time, PredictionPrecision precision, out ManoeuvreAnchor anchor)
        {
            anchor = default;
            double now = _universe.Time;
            if (!_universe.TryGetVehicle(vehicle, out VehicleState state) || !HasTrajectory(state) || !(time >= now) || double.IsInfinity(time))
            {
                return false;
            }

            _nodes.Clear();
            IReadOnlyList<ManoeuvreNode> nodes = (plan ?? FlightPlan.Empty).Nodes;
            for (int i = 0; i < nodes.Count && nodes[i].Time < time; i++)
            {
                _nodes.Add(nodes[i]);
            }

            var request = new PredictionRequest(state.ReferenceBody, state.State, now, _settings.MaxPatchLimit, time - now, BodyId.None, precision);
            _predictor.Predict(request, _nodes, _prediction);
            if (_prediction.Patches.Count == 0)
            {
                return false;
            }

            int index;
            if (!_prediction.TryGetPatchAt(time, out index))
            {
                int last = _prediction.Patches.Count - 1;
                if (_prediction.Patches[last].End != TrajectoryPatchEnd.ClosedOrbit)
                {
                    return false;
                }

                index = last;
            }

            TrajectoryPatch patch = _prediction.Patches[index];
            if (patch.End == TrajectoryPatchEnd.Impact && time >= patch.EndTime)
            {
                return false;
            }

            double mu = _catalog.Get(patch.Body).GravitationalParameter;
            StateVector there = _orbitMath.Propagate(patch.StartState, mu, time - patch.StartTime);
            anchor = new ManoeuvreAnchor(time, patch.Body, there, ManoeuvreBasis.At(there), mu, index);
            return true;
        }

        /// <summary>Only a free vehicle has a trajectory to plan on (UX §13: landed — no trajectory).</summary>
        static bool HasTrajectory(VehicleState vehicle) =>
            vehicle.Situation == Situation.Flying || vehicle.Situation == Situation.Coasting;
    }
}

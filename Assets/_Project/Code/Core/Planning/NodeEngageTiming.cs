using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The reference <see cref="INodeEngageTiming"/>. The node's burn vector is anchored as EXEC anchors it (<see cref="IManoeuvreAnchoring"/>,
    /// the node's Δv in its orbit basis at the node time, inertial) and kept for the plan revision, node, reference body and the
    /// vehicle's sensed Δv (any thrust since invalidates it) in a few slots (one prediction per plan edit, burn and node, not per frame); the turn is judged from the attitude now each call (<see cref="IAttitudeAuthority.OrientTime"/>).
    /// A checkpoint restore rewinds the revision and node ids, so it empties the slots (<see cref="ICheckpointRestoreListener"/>, S5 T9 review C1).
    /// </summary>
    public sealed class NodeEngageTiming : INodeEngageTiming, ICheckpointRestoreListener
    {
        readonly IUniverseReader _universe;
        readonly IFlightPlanReader _plans;
        readonly IManoeuvreAnchoring _anchoring;
        readonly INodeBurnTiming _timing;
        readonly IAttitudeAuthority _authority;
        readonly NodeExecutionSettings _settings;

        const int Slots = 8;
        readonly VehicleId[] _cachedVehicle = new VehicleId[Slots];
        readonly int[] _cachedRevision = { -1, -1, -1, -1, -1, -1, -1, -1 }, _cachedNode = { -1, -1, -1, -1, -1, -1, -1, -1 };
        readonly Vector3d[] _cachedSensed = new Vector3d[Slots];
        readonly BodyId[] _cachedBody = new BodyId[Slots];
        readonly Vector3d[] _cachedDirection = new Vector3d[Slots];
        readonly bool[] _cachedValid = new bool[Slots];
        int _nextSlot;

        public NodeEngageTiming(IUniverseReader universe, IFlightPlanReader plans, IManoeuvreAnchoring anchoring, INodeBurnTiming timing, IAttitudeAuthority authority,
            NodeExecutionSettings settings)
        {
            _universe = universe;
            _plans = plans;
            _anchoring = anchoring;
            _timing = timing;
            _authority = authority;
            _settings = settings;
        }

        public void OnCheckpointRestored()
        {
            for (int k = 0; k < Slots; k++)
            {
                _cachedVehicle[k] = VehicleId.None;
                _cachedRevision[k] = -1;
                _cachedNode[k] = -1;
                _cachedValid[k] = false;
            }

            _nextSlot = 0;
        }

        public NodeEngage Engage(VehicleId vehicle, int nodeIndex)
        {
            FlightPlan plan = _plans.PlanOf(vehicle);
            if (nodeIndex < 0 || nodeIndex >= plan.Count || !_universe.TryGetVehicle(vehicle, out IVehicleReader reader))
            {
                return NodeEngage.Unknown;
            }

            ManoeuvreNode node = plan.Nodes[nodeIndex];
            int slot = -1;
            for (int k = 0; k < Slots && slot < 0; k++)
            {
                if (_cachedVehicle[k] == vehicle && _cachedRevision[k] == plan.Revision && _cachedNode[k] == node.Id && _cachedBody[k] == reader.ReferenceBody
                    && _cachedSensed[k] == reader.SensedDeltaV)
                {
                    slot = k;
                }
            }

            if (slot < 0)
            {
                slot = _nextSlot;
                _nextSlot = (_nextSlot + 1) % Slots;
                _cachedVehicle[slot] = vehicle;
                _cachedRevision[slot] = plan.Revision;
                _cachedNode[slot] = node.Id;
                _cachedBody[slot] = reader.ReferenceBody;
                _cachedSensed[slot] = reader.SensedDeltaV;
                bool anchored = _anchoring.TryAnchor(vehicle, plan, node.Time, PredictionPrecision.Fine, out ManoeuvreAnchor anchor);
                _cachedDirection[slot] = anchored ? node.DeltaVIn(anchor.Basis) : Vector3d.Zero;
                _cachedValid[slot] = anchored && _cachedDirection[slot].SqrMagnitude > 0;
            }

            double ignition = _timing.IgnitionTime(vehicle, nodeIndex);
            if (!_cachedValid[slot] || double.IsNaN(ignition))
            {
                return NodeEngage.Unknown;
            }

            // The turn from the nose now to the burn vector, timed by the attitude authority's forecast (the controller's own slew rule).
            double angle = Vector3d.Angle(reader.Attitude.Rotate(Vector3d.UnitZ), _cachedDirection[slot]);
            double time = _authority.OrientTime(vehicle, angle);
            bool possible = !double.IsInfinity(time) && !double.IsNaN(time);
            double engageBy = possible ? ignition - time - _settings.EngageMargin : double.NegativeInfinity;
            return new NodeEngage(angle, time, possible && time > 0 ? angle / time : 0.0, ignition, engageBy);
        }
    }
}

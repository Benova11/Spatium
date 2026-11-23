using System.Collections.Generic;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="INodeBurnRecorder"/> (S4 T11: the hand-flown burn's baseline moved from presentation into Core, saved):
    /// <list type="bullet">
    /// <item>EXEC ignited on a node → its ignition seeds the record (<see cref="NodeExecutionMemory.SensedAtIgnition"/>, the same baseline
    /// as <see cref="BurnRemaining"/>), with no credit limit (EXEC's burn ends with the program).</item>
    /// <item>Otherwise, while the vehicle gives thrust: the burn's node is the latest whose ignition window is open — from
    /// t_n − t½ − <see cref="PlanningSettings.ImminentWindow"/> (lit early, on time, or after t_n by hand) to the <b>credit window's close</b>
    /// t_n + t½ + the imminent window (S4 review, routed to S5 T4); the first such step takes the record for it.</item>
    /// <item>A hand-flown record is closed (<see cref="NodeBurnRecord.WithClosed"/>) the first step after its window: later thrust — the
    /// powered descent after a hand-flown deorbit — is never counted against the node.</item>
    /// </list>
    /// A record is never overwritten for its own node, so a take-over (EXEC → hand, or hand → EXEC after ignition keeps its own) and
    /// warp leave it; a later node's burn replaces it.
    /// <para>The ignition times are cached per vehicle and plan revision (<see cref="FlightPlan.Revision"/>): the burn estimate is not
    /// recomputed every step (S4 review). A derived cache, not saved: after a load the first step recomputes it, and a checkpoint restore
    /// (which rewinds the revision) drops it (<see cref="ICheckpointRestoreListener"/>, S5 T9 review C1). A node whose ignition cannot be
    /// timed (NaN) is skipped, not taken as the end of the plan (C14).</para>
    /// </summary>
    public sealed class NodeBurnRecorder : INodeBurnRecorder, ICheckpointRestoreListener
    {
        readonly INodeBurnTiming _timing;
        readonly IVehicleTelemetry _telemetry;
        readonly PlanningSettings _settings;
        readonly Dictionary<VehicleId, IgnitionCache> _cache = new Dictionary<VehicleId, IgnitionCache>();

        public NodeBurnRecorder(INodeBurnTiming timing, IVehicleTelemetry telemetry, PlanningSettings settings)
        {
            _timing = timing;
            _telemetry = telemetry;
            _settings = settings;
        }

        public void Record(VehicleState vehicle, double now)
        {
            FlightProgramState program = vehicle.Program;
            NodeExecutionMemory exec = program.Execution;
            if (program.Active == FlightProgramId.Execute && BurnRemaining.IsIgnited(in exec))
            {
                if (!vehicle.BurnRecord.Covers(exec.NodeId))
                {
                    vehicle.BurnRecord = new NodeBurnRecord(exec.NodeId, exec.SensedAtIgnition, exec.ThrottleOpenedAt);
                }

                return;
            }

            NodeBurnRecord record = vehicle.BurnRecord;
            if (record.IsSet && !record.IsClosed && now > record.CreditUntil)
            {
                vehicle.BurnRecord = record.WithClosed(vehicle.SensedDeltaV);
            }

            FlightPlan plan = vehicle.FlightPlan;
            if (plan.Count == 0 || !_telemetry.TryGet(vehicle.Id, out VehicleTelemetrySnapshot telemetry) || !(telemetry.Thrust > 0))
            {
                return;
            }

            // The burn's node: the latest whose ignition window has opened (lit early, on time, or after t_n by hand) and not yet closed.
            IgnitionCache cache = Ignitions(vehicle);
            int index = -1;
            for (int i = 0; i < plan.Count; i++)
            {
                if (now >= cache.Ignition[i] - _settings.ImminentWindow)
                {
                    index = i;
                }
            }

            if (index < 0 || vehicle.BurnRecord.Covers(plan.Nodes[index].Id))
            {
                return;
            }

            double node = plan.Nodes[index].Time;
            double close = node + (node - cache.Ignition[index]) + _settings.ImminentWindow;
            if (now <= close)
            {
                vehicle.BurnRecord = new NodeBurnRecord(plan.Nodes[index].Id, vehicle.SensedDeltaV, now, close);
            }
        }

        public void OnCheckpointRestored() => _cache.Clear();

        /// <summary>The vehicle's node ignition times for its plan's current revision (recomputed only when the plan changes).</summary>
        IgnitionCache Ignitions(VehicleState vehicle)
        {
            FlightPlan plan = vehicle.FlightPlan;
            if (_cache.TryGetValue(vehicle.Id, out IgnitionCache cache) && cache.Revision == plan.Revision && cache.Count == plan.Count)
            {
                return cache;
            }

            cache = cache ?? new IgnitionCache();
            if (cache.Ignition.Length < plan.Count)
            {
                cache.Ignition = new double[plan.Count];
            }

            for (int i = 0; i < plan.Count; i++)
            {
                cache.Ignition[i] = _timing.IgnitionTime(vehicle.Id, i);
            }

            cache.Revision = plan.Revision;
            cache.Count = plan.Count;
            _cache[vehicle.Id] = cache;
            return cache;
        }

        sealed class IgnitionCache
        {
            public int Revision = -1, Count;
            public double[] Ignition = new double[4];
        }
    }
}

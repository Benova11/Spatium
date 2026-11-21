using Spatium.Core.Planning;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="INodeBurnRecorder"/> (S4 T11: the hand-flown burn's baseline moved from presentation into Core, saved):
    /// <list type="bullet">
    /// <item>EXEC ignited on a node → its ignition seeds the record (<see cref="NodeExecutionMemory.SensedAtIgnition"/>, the same baseline
    /// as <see cref="BurnRemaining"/>).</item>
    /// <item>Otherwise, while the vehicle gives thrust: the burn's node is the latest whose ignition window has opened (from
    /// t_n − t½ − <see cref="PlanningSettings.ImminentWindow"/>: lit early, on time, or after t_n by hand); the first such step takes
    /// the record for it.</item>
    /// </list>
    /// A record is never overwritten for its own node, so a take-over (EXEC → hand, or hand → EXEC after ignition keeps its own) and
    /// warp leave it; a later node's burn replaces it.
    /// </summary>
    public sealed class NodeBurnRecorder : INodeBurnRecorder
    {
        readonly INodeBurnTiming _timing;
        readonly IVehicleTelemetry _telemetry;
        readonly PlanningSettings _settings;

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

            FlightPlan plan = vehicle.FlightPlan;
            if (plan.Count == 0 || !_telemetry.TryGet(vehicle.Id, out VehicleTelemetrySnapshot telemetry) || !(telemetry.Thrust > 0))
            {
                return;
            }

            // The burn's node: the latest whose ignition window has opened (lit early, on time, or after t_n by hand).
            int index = -1;
            for (int i = 0; i < plan.Count && now >= _timing.IgnitionTime(vehicle.Id, i) - _settings.ImminentWindow; i++)
            {
                index = i;
            }

            if (index >= 0 && !vehicle.BurnRecord.Covers(plan.Nodes[index].Id))
            {
                vehicle.BurnRecord = new NodeBurnRecord(plan.Nodes[index].Id, vehicle.SensedDeltaV, now);
            }
        }
    }
}

using Spatium.Core.Planning;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="INodeBurnRecorder"/> (S4 T11: the hand-flown burn's baseline moved from presentation into Core, saved):
    /// <list type="bullet">
    /// <item>EXEC ignited on a node → its ignition seeds the record (<see cref="NodeExecutionMemory.SensedAtIgnition"/>, the same baseline
    /// as <see cref="BurnRemaining"/>).</item>
    /// <item>Otherwise, the next node (the earliest at or after now) whose record is not set: the record is taken the first step the
    /// vehicle gives thrust inside the node's ignition window — from t_n − t½ − <see cref="PlanningSettings.ImminentWindow"/> (lit early
    /// by hand) on.</item>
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
            int index = NextNode(plan, now);
            if (index < 0 || vehicle.BurnRecord.Covers(plan.Nodes[index].Id) || !_telemetry.TryGet(vehicle.Id, out VehicleTelemetrySnapshot telemetry)
                || !(telemetry.Thrust > 0))
            {
                return;
            }

            if (now >= _timing.IgnitionTime(vehicle.Id, index) - _settings.ImminentWindow)
            {
                vehicle.BurnRecord = new NodeBurnRecord(plan.Nodes[index].Id, vehicle.SensedDeltaV, now);
            }
        }

        static int NextNode(FlightPlan plan, double now)
        {
            for (int i = 0; i < plan.Count; i++)
            {
                if (plan.Nodes[i].Time >= now)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}

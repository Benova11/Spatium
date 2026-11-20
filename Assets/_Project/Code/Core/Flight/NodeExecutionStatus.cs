using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The real <see cref="INodeExecutionStatus"/>, read off the vehicle's input (the program's memory travels there):
    /// BURNING while EXEC is engaged on the node from BURN to CUT-OFF; DONE when EXEC's last run on the node completed with a
    /// residual within <see cref="NodeExecutionSettings.DoneResidual"/> (that node has then left the plan; a UI still holding
    /// its id shows DONE with the report's residual). The burn read-out uses <see cref="BurnRemaining"/>, the program's own measure.
    /// </summary>
    public sealed class NodeExecutionStatus : INodeExecutionStatus
    {
        readonly IControlInputBuffer _inputs;
        readonly IUniverseReader _universe;
        readonly IVehicleTelemetry _telemetry;
        readonly NodeExecutionSettings _settings;

        public NodeExecutionStatus(IControlInputBuffer inputs, IUniverseReader universe, IVehicleTelemetry telemetry, NodeExecutionSettings settings)
        {
            _inputs = inputs;
            _universe = universe;
            _telemetry = telemetry;
            _settings = settings;
        }

        public NodeExecutionPhase PhaseOf(VehicleId vehicle, int nodeId)
        {
            if (!_inputs.TryRead(vehicle, out ControlInput input))
            {
                return NodeExecutionPhase.None;
            }

            if (input.Program == FlightProgramId.Execute)
            {
                return input.Execution.NodeId == nodeId && BurnRemaining.IsIgnited(input.Execution) ? NodeExecutionPhase.Burning : NodeExecutionPhase.None;
            }

            ProgramReport report = input.Report;
            return input.Outcome == ProgramOutcome.Completed && report.Program == FlightProgramId.Execute && report.NodeId == nodeId
                   && report.Value2 <= _settings.DoneResidual
                ? NodeExecutionPhase.Done
                : NodeExecutionPhase.None;
        }

        public bool TryGetBurn(VehicleId vehicle, out BurnProgress burn)
        {
            burn = default;
            if (!_inputs.TryRead(vehicle, out ControlInput input) || input.Program != FlightProgramId.Execute
                || input.Execution.Phase == Flight.ProgramPhase.None || !_universe.TryGetVehicle(vehicle, out IVehicleReader reader))
            {
                return false;
            }

            NodeExecutionMemory memory = input.Execution;
            Vector3d remaining = BurnRemaining.Vector(in memory, reader.Position, reader.Velocity, reader.SensedDeltaV);
            double along = BurnRemaining.Along(in memory, reader.Position, reader.Velocity, reader.SensedDeltaV);
            _telemetry.TryGet(vehicle, out VehicleTelemetrySnapshot telemetry);
            bool firing = BurnRemaining.IsIgnited(in memory) && telemetry.Thrust > 0;
            double timeLeft = firing ? along * telemetry.Mass / telemetry.Thrust : double.NaN;
            burn = new BurnProgress(memory.NodeId, memory.Body, memory.IgnitionTime - _universe.Time, remaining, along, timeLeft,
                Vector3d.Angle(reader.Attitude.Rotate(Vector3d.UnitZ), memory.DeltaV), firing);
            return true;
        }
    }
}

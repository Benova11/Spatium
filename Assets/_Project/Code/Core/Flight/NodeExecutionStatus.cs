using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The real <see cref="INodeExecutionStatus"/>, read off the vehicle's saved program state (<see cref="IVehicleReader.Program"/>):
    /// BURNING while EXEC is engaged on the node from BURN to CUT-OFF, or — flown by hand — while the vehicle's burn record
    /// (<see cref="VehicleState.BurnRecord"/>) covers the node inside its credit window and the engines give thrust; DONE when EXEC's last run on the node completed with a
    /// residual within <see cref="NodeExecutionSettings.DoneResidual"/> (that node has then left the plan; a UI still holding
    /// its id shows DONE with the report's residual). The burn read-out uses <see cref="BurnRemaining"/>, the program's own measure.
    /// </summary>
    public sealed class NodeExecutionStatus : INodeExecutionStatus
    {
        readonly IUniverseReader _universe;
        readonly IVehicleTelemetry _telemetry;
        readonly NodeExecutionSettings _settings;
        readonly INodeBurnCalculator _burns;

        public NodeExecutionStatus(IUniverseReader universe, IVehicleTelemetry telemetry, NodeExecutionSettings settings, INodeBurnCalculator burns)
        {
            _universe = universe;
            _telemetry = telemetry;
            _settings = settings;
            _burns = burns;
        }

        public NodeExecutionPhase PhaseOf(VehicleId vehicle, int nodeId)
        {
            if (!_universe.TryGetVehicle(vehicle, out IVehicleReader reader))
            {
                return NodeExecutionPhase.None;
            }

            IFlightProgramReader program = reader.Program;
            if (program.Active == FlightProgramId.Execute)
            {
                return program.Execution.NodeId == nodeId && BurnRemaining.IsIgnited(program.Execution) ? NodeExecutionPhase.Burning : NodeExecutionPhase.None;
            }

            // Flown by hand (or taken over from EXEC mid-burn): its burn record covers it, its credit window is open (a later burn — the
            // powered descent after a hand-flown deorbit — is not this node's) and the engines give thrust.
            NodeBurnRecord record = reader.BurnRecord;
            if (record.Covers(nodeId) && !record.IsClosed && _universe.Time <= record.CreditUntil
                && _telemetry.TryGet(vehicle, out VehicleTelemetrySnapshot telemetry) && telemetry.Thrust > 0)
            {
                return NodeExecutionPhase.Burning;
            }

            ProgramReport report = program.Report;
            return program.Outcome == ProgramOutcome.Completed && report.Program == FlightProgramId.Execute && report.NodeId == nodeId
                   && report.Value2 <= _settings.DoneResidual
                ? NodeExecutionPhase.Done
                : NodeExecutionPhase.None;
        }

        public bool TryGetBurn(VehicleId vehicle, out BurnProgress burn)
        {
            burn = default;
            if (!_universe.TryGetVehicle(vehicle, out IVehicleReader reader) || reader.Program.Active != FlightProgramId.Execute
                || reader.Program.Execution.Phase == ProgramPhase.None)
            {
                return false;
            }

            NodeExecutionMemory memory = reader.Program.Execution;
            Vector3d remaining = BurnRemaining.Vector(in memory, reader.Position, reader.Velocity, reader.SensedDeltaV);
            double along = BurnRemaining.Along(in memory, reader.Position, reader.Velocity, reader.SensedDeltaV);
            _telemetry.TryGet(vehicle, out VehicleTelemetrySnapshot telemetry);
            bool firing = BurnRemaining.IsIgnited(in memory) && telemetry.Thrust > 0;
            // Gate B4: the time left is the planner's own estimate of the remaining Δv across the stages still to burn (full throttle,
            // EXEC's g-limit) — the same rule the node panel's burn time uses, so it reads the plan's time at ignition, staging included.
            double timeLeft = firing ? TimeLeft(vehicle, along, in telemetry) : double.NaN;
            burn = new BurnProgress(memory.NodeId, memory.Body, memory.IgnitionTime - _universe.Time, remaining, along, timeLeft,
                Vector3d.Angle(reader.Attitude.Rotate(Vector3d.UnitZ), memory.DeltaV), firing);
            return true;
        }

        double TimeLeft(VehicleId vehicle, double along, in VehicleTelemetrySnapshot telemetry)
        {
            if (!(along > 0))
            {
                return double.NaN;
            }

            var conditions = new BurnConditions(1.0, _settings.MaxAcceleration, 0.0, 0.0, double.PositiveInfinity);
            double staged = _burns.Estimate(vehicle, along, in conditions, System.Array.Empty<BurnStageSegment>()).BurnTime;
            return staged > 0 ? staged : BurnRemaining.TimeLeft(along, in telemetry);
        }

        public bool TryGetRemainingDeltaV(VehicleId vehicle, out Vector3d remaining, out double magnitude)
        {
            bool flying = TryGetBurn(vehicle, out BurnProgress burn);
            remaining = burn.Remaining;
            magnitude = burn.RemainingMagnitude;
            return flying;
        }
    }
}

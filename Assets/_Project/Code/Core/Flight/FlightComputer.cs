using System;
using System.Collections.Generic;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>The reference <see cref="IFlightComputer"/>, over the program table and the vehicles' inputs.</summary>
    public sealed class FlightComputer : IFlightComputer
    {
        readonly IFlightProgramTable _table;
        readonly IControlInputBuffer _inputs;
        readonly IUniverseReader _universe;
        readonly IFlightPlanReader _plans;
        readonly FlightProgramId[] _ids;

        public FlightComputer(IFlightProgramTable table, IControlInputBuffer inputs, IUniverseReader universe, IFlightPlanReader plans)
        {
            _table = table;
            _inputs = inputs;
            _universe = universe;
            _plans = plans;
            _ids = new FlightProgramId[table.Programs.Count];
            for (int i = 0; i < _ids.Length; i++)
            {
                _ids[i] = table.Programs[i].Id;
            }
        }

        public IReadOnlyList<FlightProgramId> Programs => _ids;

        public IReadOnlyList<ProgramPhase> PhasesOf(FlightProgramId program) =>
            _table.TryGet(program, out IFlightProgram found) ? found.Phases : Array.Empty<ProgramPhase>();

        public ProgramRefusal Availability(VehicleId vehicle, FlightProgramId program)
        {
            if (!_table.TryGet(program, out IFlightProgram found) || !_universe.TryGetVehicle(vehicle, out IVehicleReader reader)
                || reader.Situation == Situation.Destroyed)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NotFlying);
            }

            _inputs.TryRead(vehicle, out ControlInput input);
            return found.Availability(reader, input.WithProgram(program));
        }

        public ProgramStatus Status(VehicleId vehicle)
        {
            if (!_inputs.TryRead(vehicle, out ControlInput input))
            {
                return ProgramStatus.Off;
            }

            if (input.ProgramEngaged)
            {
                return _table.TryGetEngaged(in input, out IFlightProgram program) && _universe.TryGetVehicle(vehicle, out IVehicleReader reader)
                    ? program.Status(reader, in input)
                    : ProgramStatus.Off;
            }

            ProgramState state = input.Outcome == ProgramOutcome.None || input.Outcome == ProgramOutcome.InterruptedByPilot ? ProgramState.Off
                : input.Outcome == ProgramOutcome.Refused ? ProgramState.Refused
                : ProgramState.Done;
            return new ProgramStatus(input.Report.Program, state, ProgramPhase.None, ProgramStatusKind.None, double.NaN, double.NaN, double.NaN, -1,
                input.Outcome, input.Report, input.Refusal);
        }

        public FlightProgramId DefaultSelection(VehicleId vehicle)
        {
            FlightPlan plan = _plans.PlanOf(vehicle);
            double now = _universe.Time;
            for (int i = 0; i < plan.Count; i++)
            {
                if (plan.Nodes[i].Time >= now && _table.TryGet(FlightProgramId.Execute, out _))
                {
                    return FlightProgramId.Execute;
                }
            }

            return _table.TryGet(FlightProgramId.Descent, out _) && Availability(vehicle, FlightProgramId.Descent).IsAvailable
                ? FlightProgramId.Descent
                : FlightProgramId.Ascent;
        }
    }
}

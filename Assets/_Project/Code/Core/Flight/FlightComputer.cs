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

        /// <summary>The default selection's order after a future node (UX §6.1, §8.1): the first available wins.</summary>
        static readonly FlightProgramId[] Preferred = { FlightProgramId.Entry, FlightProgramId.Descent, FlightProgramId.SurfaceAscent };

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
            return found.Availability(reader, in input);
        }

        public ProgramStatus Status(VehicleId vehicle)
        {
            if (!_universe.TryGetVehicle(vehicle, out IVehicleReader reader))
            {
                return ProgramStatus.Off;
            }

            IFlightProgramReader state = reader.Program;
            if (state.Engaged)
            {
                return _table.TryGet(state.Active, out IFlightProgram program) ? program.Status(reader, state) : ProgramStatus.Off;
            }

            ProgramState done = state.Outcome == ProgramOutcome.None || state.Outcome == ProgramOutcome.InterruptedByPilot ? ProgramState.Off
                : state.Outcome == ProgramOutcome.Refused ? ProgramState.Refused
                : ProgramState.Done;
            return new ProgramStatus(state.Report.Program, done, ProgramPhase.None, ProgramStatusKind.None, double.NaN, double.NaN, double.NaN, -1,
                state.Outcome, state.Report, state.Refusal);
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

            // Then the first available of ENTRY (UX §8.1: an atmosphere ahead and a heat shield aboard), DESCENT, ASCENT from a surface; else ASCENT.
            for (int i = 0; i < Preferred.Length; i++)
            {
                if (_table.TryGet(Preferred[i], out _) && Availability(vehicle, Preferred[i]).IsAvailable)
                {
                    return Preferred[i];
                }
            }

            return FlightProgramId.Ascent;
        }
    }
}

using Spatium.Core.Power;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The flight computer's step (first in the order, before Control). For every vehicle:
    /// <list type="number">
    /// <item>A pending flight-computer request (<see cref="ControlInput.ProgramRequestCount"/> past
    /// <see cref="FlightProgramState.RequestsConsumed"/>) is acted on once: engage the program asked for (afresh), or — a request
    /// for none — the pilot takes over (<see cref="ProgramOutcome.InterruptedByPilot"/>). One program at a time: an engage
    /// replaces whatever ran.</item>
    /// <item>The engaged program (<see cref="IFlightProgramTable"/>) runs on the current state: on its first step its engage
    /// conditions are checked (<see cref="IFlightProgram.Availability"/>; a failure refuses with the reason) and the vehicle's
    /// <see cref="VehicleState.StructuralBreaks"/> is stamped; once that count differs the program lets go
    /// (<see cref="ProgramOutcome.BrokenUp"/>) — it never flies, or stages, what is left of the vehicle (a commanded separation
    /// is not a break). A destroyed vehicle's program lets go (<see cref="ProgramOutcome.VehicleLost"/>); with the bus dead it halts
    /// (<see cref="ProgramOutcome.PowerLost"/>, the plan kept).</item>
    /// <item>The program's command for the step is written to the vehicle's input, so Control flies it.</item>
    /// <item>First, for every vehicle engaged or not: the start of a node burn is recorded (<see cref="INodeBurnRecorder"/>, the saved
    /// baseline of the burn's remaining Δv whoever flies it).</item>
    /// </list>
    /// Programs run once per fixed step whatever the frame rate or warp, in the game and in headless runs alike; their state is
    /// the vehicle's saved <see cref="FlightProgramState"/>.
    /// </summary>
    public sealed class GuidancePhase : ISimulationPhase
    {
        readonly IControlInputBuffer _inputs;
        readonly IUniverseReader _universe;
        readonly IFlightProgramTable _programs;
        readonly INodeBurnRecorder _burns;
        readonly IVehiclePower _power;

        public GuidancePhase(IControlInputBuffer inputs, IUniverseReader universe, IFlightProgramTable programs, INodeBurnRecorder burns, IVehiclePower power)
        {
            _power = power;
            _burns = burns;
            _inputs = inputs;
            _universe = universe;
            _programs = programs;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            for (int i = 0; i < universe.Vehicles.Count; i++)
            {
                VehicleState vehicle = universe.Vehicles[i];
                _burns.Record(vehicle, context.Time);
                FlightProgramState program = vehicle.Program;
                _inputs.TryRead(vehicle.Id, out ControlInput input);
                if (input.ProgramRequestCount > program.RequestsConsumed)
                {
                    program.RequestsConsumed = input.ProgramRequestCount;
                    if (input.ProgramRequest != FlightProgramId.None)
                    {
                        program.Engage(input.ProgramRequest, input.Ascent);
                    }
                    else if (program.Engaged)
                    {
                        program.Release(ProgramOutcome.InterruptedByPilot);
                    }
                }

                if (!program.Engaged)
                {
                    continue;
                }

                if (vehicle.Situation == Situation.Destroyed)
                {
                    program.Release(ProgramOutcome.VehicleLost);
                    continue;
                }

                if (!_power.IsPowered(vehicle))
                {
                    program.Release(ProgramOutcome.PowerLost);
                    continue;
                }

                if (!_programs.TryGet(program.Active, out IFlightProgram flown) || !_universe.TryGetVehicle(vehicle.Id, out IVehicleReader reader))
                {
                    program.Refuse(ProgramRefusal.Of(ProgramRefusalKind.NotFlying));
                    continue;
                }

                if (program.BreakStamp != FlightProgramState.NotStamped && program.BreakStamp != vehicle.StructuralBreaks)
                {
                    program.Release(ProgramOutcome.BrokenUp);
                    continue;
                }

                if (program.BreakStamp == FlightProgramState.NotStamped)
                {
                    ProgramRefusal refusal = flown.Availability(reader, in input);
                    if (!refusal.IsAvailable)
                    {
                        program.Refuse(in refusal);
                        continue;
                    }

                    program.BreakStamp = vehicle.StructuralBreaks;
                }

                _inputs.Write(vehicle.Id, flown.Step(reader, in input, program, in context));
            }
        }
    }
}

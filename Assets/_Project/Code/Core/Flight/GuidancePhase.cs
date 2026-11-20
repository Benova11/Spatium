using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The flight computer's step (first in the order, before Control): for every vehicle whose latest input engages a
    /// flight program (<see cref="IFlightProgramTable"/>), runs that program on the current state and writes what it returns
    /// back as the vehicle's input — its command, still engaged and carrying its memory, or its last command disengaged with
    /// the outcome — so programs run once per fixed step whatever the frame rate or warp, in the game and in headless runs
    /// alike. A program's state lives only in the input and the vehicle state. The rules common to every program live here:
    /// <list type="bullet">
    /// <item>On a program's first step its engage conditions are checked (<see cref="IFlightProgram.Availability"/>); a failure
    /// writes the input back refused (<see cref="ProgramOutcome.Refused"/> with the reason), the pilot's command kept.</item>
    /// <item>The first run stamps the input with the vehicle's <see cref="VehicleState.StructuralBreaks"/>; once the count
    /// differs the program lets go (<see cref="ProgramOutcome.BrokenUp"/>) — it never flies, or stages, what is left of the
    /// vehicle (a commanded stage separation is not a break).</item>
    /// <item>A destroyed vehicle's program lets go (<see cref="ProgramOutcome.VehicleLost"/>). The pieces a break leaves (no
    /// input) run nothing.</item>
    /// </list>
    /// </summary>
    public sealed class GuidancePhase : ISimulationPhase
    {
        readonly IControlInputBuffer _inputs;
        readonly IUniverseReader _universe;
        readonly IFlightProgramTable _programs;

        public GuidancePhase(IControlInputBuffer inputs, IUniverseReader universe, IFlightProgramTable programs)
        {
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
                if (!_inputs.TryRead(vehicle.Id, out ControlInput input) || !input.ProgramEngaged)
                {
                    continue;
                }

                if (vehicle.Situation == Situation.Destroyed)
                {
                    _inputs.Write(vehicle.Id, input.DisengagedBy(ProgramOutcome.VehicleLost));
                    continue;
                }

                if (!_programs.TryGetEngaged(in input, out IFlightProgram program) || !_universe.TryGetVehicle(vehicle.Id, out IVehicleReader reader))
                {
                    _inputs.Write(vehicle.Id, input.RefusedBy(ProgramRefusal.Of(ProgramRefusalKind.NotFlying)));
                    continue;
                }

                if (input.BreakStamp != ControlInput.NotStamped && input.BreakStamp != vehicle.StructuralBreaks)
                {
                    _inputs.Write(vehicle.Id, input.DisengagedBy(ProgramOutcome.BrokenUp));
                    continue;
                }

                if (input.BreakStamp == ControlInput.NotStamped)
                {
                    ProgramRefusal refusal = program.Availability(reader, in input);
                    if (!refusal.IsAvailable)
                    {
                        _inputs.Write(vehicle.Id, input.RefusedBy(in refusal));
                        continue;
                    }
                }

                ControlInput next = program.Step(reader, in input, in context);
                _inputs.Write(vehicle.Id, next.ProgramEngaged && next.BreakStamp == ControlInput.NotStamped ? next.Stamped(vehicle.StructuralBreaks) : next);
            }
        }
    }
}

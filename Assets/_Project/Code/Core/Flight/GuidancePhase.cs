using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The flight computer's step (first in the order, before Control): for every vehicle whose latest input engages a
    /// flight program (<see cref="IFlightProgramTable"/>; the ascent now), runs that program on the current state and writes
    /// what it returns back as the vehicle's input — its command, still engaged and carrying its memory, or its last
    /// command disengaged with the outcome — so programs run once per fixed step whatever the frame rate or warp, in the
    /// game and in headless runs alike. A program's state lives only in the input and the vehicle state. Destroyed vehicles
    /// and the pieces a break leaves (no input) run nothing.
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
                if (vehicle.Situation == Situation.Destroyed
                    || !_inputs.TryRead(vehicle.Id, out ControlInput input)
                    || !_programs.TryGetEngaged(in input, out IFlightProgram program)
                    || !_universe.TryGetVehicle(vehicle.Id, out IVehicleReader reader))
                {
                    continue;
                }

                _inputs.Write(vehicle.Id, program.Step(reader, in input));
            }
        }
    }
}

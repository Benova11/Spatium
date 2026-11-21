using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// One DESCENT step as its phases see it (<see cref="IDescentPhase"/>): the vehicle, the pilot's input, the vehicle's program
    /// state (to release it, and the braking solution in <see cref="FlightProgramState.Guidance"/>), the step and the thrust
    /// available. An immutable value, built once per step by <see cref="DescentProgram"/>.
    /// </summary>
    public readonly struct DescentStep
    {
        public DescentStep(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, in StepContext context, double maxThrust)
        {
            Vehicle = vehicle;
            Input = input;
            Program = program;
            Context = context;
            MaxThrust = maxThrust;
        }

        public IVehicleReader Vehicle { get; }

        /// <summary>The pilot's input this step (the program's command is built on it).</summary>
        public ControlInput Input { get; }

        public FlightProgramState Program { get; }

        public StepContext Context { get; }

        /// <summary>The time at the step's start, s.</summary>
        public double Now => Context.Time;

        /// <summary>The running engines' vacuum thrust (before they light, the stage that will fire), N.</summary>
        public double MaxThrust { get; }
    }
}

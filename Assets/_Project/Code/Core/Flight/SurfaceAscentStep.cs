using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>One step of ASCENT from a surface as its phases see it: the vehicle, the pilot's input, the program state, the step.</summary>
    public readonly struct SurfaceAscentStep
    {
        public SurfaceAscentStep(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, in StepContext context)
        {
            Vehicle = vehicle;
            Input = input;
            Program = program;
            Context = context;
        }

        public IVehicleReader Vehicle { get; }
        public ControlInput Input { get; }
        public FlightProgramState Program { get; }
        public StepContext Context { get; }

        /// <summary>The step's start, s.</summary>
        public double Now => Context.Time;
    }

    /// <summary>One phase of ASCENT from a surface (a strategy in the program's phase table).</summary>
    public interface ISurfaceAscentPhase : IProgramPhaseStrategy
    {
        /// <summary>Entering the phase (the memory as the last phase left it).</summary>
        void Enter(in SurfaceAscentStep step, ref SurfaceAscentMemory memory);

        /// <summary>One step: the command to fly; true when the phase is done (the next one enters this step).</summary>
        bool Step(in SurfaceAscentStep step, ref SurfaceAscentMemory memory, out ControlInput command);
    }
}

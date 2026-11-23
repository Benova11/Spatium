using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>One ENTRY step as its phases see it: the vehicle, the pilot's input, the program state, the step, the navigation read.</summary>
    public readonly struct EntryStep
    {
        public EntryStep(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, in StepContext context, in EntryNavigationState navigation)
        {
            Vehicle = vehicle;
            Input = input;
            Program = program;
            Context = context;
            Navigation = navigation;
        }

        public IVehicleReader Vehicle { get; }
        public ControlInput Input { get; }
        public FlightProgramState Program { get; }
        public StepContext Context { get; }
        public EntryNavigationState Navigation { get; }

        public double Now => Context.Time;
    }

    /// <summary>One phase of ENTRY (a strategy in the program's phase table).</summary>
    public interface IEntryPhase : IProgramPhaseStrategy
    {
        /// <summary>True when the pilot's mode (BANK MAN, ballistic) governs the bank in this phase (ARMED, CAPTURE, GUIDED).</summary>
        bool FliesBank { get; }

        /// <summary>One step: sets the memory's <see cref="EntryMemory.BankCommand"/> and the command to fly; true when the phase is done.</summary>
        bool Step(in EntryStep step, ref EntryMemory memory, out ControlInput command);
    }
}

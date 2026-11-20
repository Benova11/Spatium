using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The ascent as a flight program: engaged by an input carrying <see cref="AscentParameters"/>
    /// (engaged with <see cref="ControlInput.WithAscent"/>), flown by <see cref="IAscentGuidance"/>. When
    /// <see cref="IAscentGuidance.IsComplete"/> holds it disengages with <see cref="ProgramOutcome.Completed"/>; otherwise the
    /// guidance decides (and may itself let go, saying why). The structural-break rule is <see cref="GuidancePhase"/>'s.
    /// </summary>
    public sealed class AscentProgram : IFlightProgram
    {
        static readonly ProgramPhase[] AscentPhases =
        {
            ProgramPhase.AscentPad, ProgramPhase.AscentGravityTurn, ProgramPhase.AscentGuided, ProgramPhase.AscentCutOff,
        };

        readonly IAscentGuidance _guidance;

        public AscentProgram(IAscentGuidance guidance)
        {
            _guidance = guidance;
        }

        public FlightProgramId Id => FlightProgramId.Ascent;

        public IReadOnlyList<ProgramPhase> Phases => AscentPhases;

        /// <summary>The ascent engages on any vehicle (as built); its parameters are checked when it first runs.</summary>
        public ProgramRefusal Availability(IVehicleReader vehicle, in ControlInput input) => ProgramRefusal.None;

        public ProgramStatus Status(IVehicleReader vehicle, IFlightProgramReader program)
        {
            PoweredGuidanceMemory memory = program.Guidance;
            ProgramPhase phase = vehicle.Situation == Situation.Prelaunch ? ProgramPhase.AscentPad
                : memory.Status == PoweredGuidanceStatus.CutOff ? ProgramPhase.AscentCutOff
                : memory.Status == PoweredGuidanceStatus.Idle ? ProgramPhase.AscentGravityTurn
                : ProgramPhase.AscentGuided;
            return ProgramStatus.Running(Id, ProgramState.Active, phase, ProgramStatusKind.Ascending,
                memory.Status == PoweredGuidanceStatus.Idle ? double.NaN : memory.TimeToGo, double.NaN, double.NaN, -1);
        }

        public ControlInput Step(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, in StepContext context)
        {
            if (program.Ascent == null)
            {
                program.Refuse(ProgramRefusal.Of(ProgramRefusalKind.NoAscentProgram));
                return input;
            }

            if (_guidance.IsComplete(vehicle, program.Ascent))
            {
                program.Release(ProgramOutcome.Completed);
                return input;
            }

            return _guidance.Guide(vehicle, in input, program, in context);
        }
    }
}

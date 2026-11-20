using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The ascent as a flight program: engaged by an input carrying <see cref="AscentParameters"/>
    /// (<see cref="ControlInput.AscentEngaged"/>), flown by <see cref="IAscentGuidance"/>.
    /// <para><b>It disengages when its vehicle's part set changes through a structural break</b> (not through a commanded
    /// stage separation, which is part of the program): the first run stamps the input with the vehicle's
    /// <see cref="VehicleState.StructuralBreaks"/> (<see cref="ControlInput.AscentBreakStamp"/>), and once the vehicle's count
    /// differs the program's last command is written back disengaged (<see cref="AscentOutcome.BrokenUp"/>) — so it never
    /// flies, or stages, what is left of the vehicle. When <see cref="IAscentGuidance.IsComplete"/> holds it disengages with
    /// <see cref="AscentOutcome.Completed"/>; otherwise the guidance decides (and may itself let go, saying why).</para>
    /// </summary>
    public sealed class AscentProgram : IFlightProgram
    {
        readonly IAscentGuidance _guidance;

        public AscentProgram(IAscentGuidance guidance)
        {
            _guidance = guidance;
        }

        public bool Engages(in ControlInput input) => input.AscentEngaged;

        public ControlInput Step(IVehicleReader vehicle, in ControlInput input)
        {
            if (input.AscentBreakStamp != ControlInput.NotStamped && input.AscentBreakStamp != vehicle.StructuralBreaks)
            {
                return input.DisengagedBy(AscentOutcome.BrokenUp);
            }

            return _guidance.IsComplete(vehicle, input.Ascent)
                ? input.DisengagedBy(AscentOutcome.Completed)
                : _guidance.Guide(vehicle, in input);
        }
    }
}

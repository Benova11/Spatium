using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The flight computer's step (first in the order, before Control): for every vehicle whose latest input engages the
    /// ascent program (<see cref="ControlInput.AscentEngaged"/>), runs <see cref="IAscentGuidance"/> on the current state
    /// and writes its command back as the vehicle's input, the program still engaged — so guidance runs once per fixed
    /// step whatever the frame rate or warp, in the game and in headless runs alike. When
    /// <see cref="IAscentGuidance.IsComplete"/> holds it writes the program's last command disengaged instead (the program
    /// disengages itself; the engine side sees <see cref="ControlInput.AscentEngaged"/> go false).
    /// <para><b>The ascent program disengages when its vehicle's part set changes through a structural break</b> (not
    /// through a commanded stage separation, which is part of the program): the first run stamps the input with the
    /// vehicle's <see cref="VehicleState.StructuralBreaks"/> (<see cref="ControlInput.AscentBreakStamp"/>), and once the
    /// vehicle's count differs the program's last command is written back disengaged — the same hand-back as completion —
    /// so it never flies, or stages, what is left of the vehicle. Either way the disengaged input says why
    /// (<see cref="ControlInput.AscentOutcome"/>). The broken-off piece has no input and no program. The
    /// program's state lives only in the input and the vehicle state.</para>
    /// </summary>
    public sealed class GuidancePhase : ISimulationPhase
    {
        readonly IControlInputBuffer _inputs;
        readonly IUniverseReader _universe;
        readonly IAscentGuidance _ascent;

        public GuidancePhase(IControlInputBuffer inputs, IUniverseReader universe, IAscentGuidance ascent)
        {
            _inputs = inputs;
            _universe = universe;
            _ascent = ascent;
        }

        public double MaxStep => double.PositiveInfinity;

        public void Step(UniverseState universe, in StepContext context)
        {
            for (int i = 0; i < universe.Vehicles.Count; i++)
            {
                VehicleState vehicle = universe.Vehicles[i];
                if (vehicle.Situation == Situation.Destroyed
                    || !_inputs.TryRead(vehicle.Id, out ControlInput input) || !input.AscentEngaged
                    || !_universe.TryGetVehicle(vehicle.Id, out IVehicleReader reader))
                {
                    continue;
                }

                AscentParameters parameters = input.Ascent;
                bool broken = input.AscentBreakStamp != ControlInput.NotStamped && input.AscentBreakStamp != vehicle.StructuralBreaks;
                if (broken)
                {
                    _inputs.Write(vehicle.Id, input.DisengagedBy(AscentOutcome.BrokenUp));
                    continue;
                }

                if (_ascent.IsComplete(reader, parameters))
                {
                    _inputs.Write(vehicle.Id, input.DisengagedBy(AscentOutcome.Completed));
                    continue;
                }

                ControlInput guided = _ascent.Guide(reader, parameters);
                _inputs.Write(vehicle.Id, guided.WithAscent(parameters, vehicle.StructuralBreaks));
            }
        }
    }
}

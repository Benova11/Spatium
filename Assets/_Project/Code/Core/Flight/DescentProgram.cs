using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// DESCENT, the powered-descent program (flight-dynamics brief §D "descent program"; UX §7.5): from a low periapsis over an
    /// airless body to touchdown at the target site. Pure: its memory is <see cref="FlightProgramState.Descent"/> (saved on the
    /// vehicle). Frame: the site frame (up, downrange) turning with the body; surface-relative velocity v_s = v − ω × r
    /// (<see cref="IDescentSiteGeometry"/>).
    /// <para>A dispatcher: the engage checks are <see cref="IDescentAvailability"/>'s; the first step's memory and entry phase
    /// <see cref="IDescentEngagement"/>'s; each phase (ARMED <see cref="DescentArmedPhase"/>, BRAKING <see cref="DescentBrakingPhase"/>,
    /// APPROACH <see cref="DescentApproachPhase"/>, TERMINAL <see cref="DescentTerminalPhase"/>, CONTACT <see cref="DescentContactPhase"/>,
    /// LANDED) is a strategy in <see cref="IDescentPhaseTable"/>, which holds the transitions. Each step, before the phase: the
    /// pilot's trim clicks (TERMINAL), the site target followed, and the Δv used since PDI (Σ |Δ sensed|) accumulated.</para>
    /// </summary>
    public sealed class DescentProgram : IFlightProgram
    {
        readonly IUniverseReader _universe;
        readonly IDescentAvailability _availability;
        readonly IDescentEngagement _engagement;
        readonly IDescentPhaseTable _phases;
        readonly IDescentThrust _thrust;
        readonly DescentSettings _settings;

        public DescentProgram(IUniverseReader universe, IDescentAvailability availability, IDescentEngagement engagement, IDescentPhaseTable phases,
            IDescentThrust thrust, DescentSettings settings)
        {
            _universe = universe;
            _availability = availability;
            _engagement = engagement;
            _phases = phases;
            _thrust = thrust;
            _settings = settings;
        }

        public FlightProgramId Id => FlightProgramId.Descent;

        public IReadOnlyList<ProgramPhase> Phases => DescentPhaseTable.Sequence;

        public ProgramRefusal Availability(IVehicleReader vehicle, in ControlInput input) => _availability.Check(vehicle, _universe.Time);

        public ProgramStatus Status(IVehicleReader vehicle, IFlightProgramReader program)
        {
            DescentMemory memory = program.Descent;
            return _phases.Get(memory.Phase).Status(vehicle, in memory, _universe.Time);
        }

        public ControlInput Step(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, in StepContext context)
        {
            var step = new DescentStep(vehicle, in input, program, in context, _thrust.MaxThrust(vehicle));
            DescentMemory memory = program.Descent;
            if (memory.Phase == ProgramPhase.None)
            {
                memory = _engagement.Start(vehicle, context.Time);
                _phases.Get(memory.Phase).Enter(in step, ref memory);
            }

            int clicks = input.DescentTrimClicks - program.TrimClicksConsumed;
            program.TrimClicksConsumed = input.DescentTrimClicks;
            if (memory.Phase == ProgramPhase.DescentTerminal)
            {
                memory.RateTrim += clicks * _settings.Terminal.TrimStep;
            }

            _engagement.FollowTarget(vehicle.Id, ref memory);
            if (memory.Phase != ProgramPhase.DescentArmed)
            {
                Vector3d sensed = vehicle.SensedDeltaV;
                memory.DeltaVUsed += (sensed - memory.SensedLast).Magnitude;
                memory.SensedLast = sensed;
            }

            if (_phases.Get(memory.Phase).Step(in step, ref memory, out ControlInput command))
            {
                memory.Phase = _phases.Next(memory.Phase);
                _phases.Get(memory.Phase).Enter(in step, ref memory);
            }

            if (program.Engaged)
            {
                program.Descent = memory;
            }

            return command;
        }
    }
}

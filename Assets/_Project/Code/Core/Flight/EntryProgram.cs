using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// ENTRY (UX §8.1, §9.3; M5 brief §C–§D, §F): PREP → ARMED → CAPTURE → GUIDED → FINAL → CHUTES → SPLASHDOWN, each a strategy in the
    /// program's phase table. Pure: its memory is <see cref="FlightProgramState.Entry"/>.
    /// <list type="bullet">
    /// <item><b>Modes</b> (<see cref="ControlInput.EntryMode"/>, the pilot's): GUIDED flies the guidance's bank; MANUAL (BANK MAN) flies the
    /// pilot's <see cref="ControlInput.BankAngle"/> while the guidance keeps computing the bank it would fly (the instruments); BALLISTIC
    /// spins the bank at <see cref="EntryGuidanceSettings.SpinRate"/>. The modes govern ARMED (before the air the entry attitude rolls the centre-of-mass offset to the bank: a spin starts
    /// at the interface), CAPTURE and GUIDED; PREP and FINAL fly lift up.</item>
    /// <item><b>Skip-out</b>: having been captured, climbing out through the interface above circular speed, the program lets go
    /// (<see cref="ProgramOutcome.SkippedOut"/>, Value1 the speed).</item>
    /// <item>It never stages: the jettison is the pilot's (PREP waits for it); the chutes are the capsule's barometric rule (it watches).</item>
    /// </list>
    /// </summary>
    public sealed class EntryProgram : IFlightProgram
    {
        static readonly ProgramPhase[] Order =
        {
            ProgramPhase.EntryPrep, ProgramPhase.EntryArmed, ProgramPhase.EntryCapture, ProgramPhase.EntryGuided, ProgramPhase.EntryFinal,
            ProgramPhase.EntryChutes, ProgramPhase.EntrySplashdown,
        };

        readonly IEntryEngagement _engagement;
        readonly IEntryNavigation _navigation;
        readonly IBodyCatalog _bodies;
        readonly ProgramPhaseTable<IEntryPhase> _phases;
        readonly EntryGuidanceSettings _settings;

        public EntryProgram(IEntryEngagement engagement, IEntryNavigation navigation, IBodyCatalog bodies, IReadOnlyList<IEntryPhase> phases,
            EntryGuidanceSettings settings)
        {
            _engagement = engagement;
            _navigation = navigation;
            _bodies = bodies;
            _phases = new ProgramPhaseTable<IEntryPhase>(Order, phases);
            _settings = settings;
        }

        public FlightProgramId Id => FlightProgramId.Entry;

        public IReadOnlyList<ProgramPhase> Phases => _phases.Sequence;

        public ProgramRefusal Availability(IVehicleReader vehicle, in ControlInput input) => _engagement.Check(vehicle);

        public ProgramStatus Status(IVehicleReader vehicle, IFlightProgramReader program)
        {
            EntryMemory memory = program.Entry;
            ProgramPhase phase = memory.Phase == ProgramPhase.None ? ProgramPhase.EntryPrep : memory.Phase;
            if (phase == ProgramPhase.EntryPrep)
            {
                return ProgramStatus.Running(Id, ProgramState.Armed, phase, ProgramStatusKind.EntryPrep, memory.InterfaceTime, double.NaN, double.NaN,
                    (int)memory.PrepMissing);
            }

            if (phase == ProgramPhase.EntryChutes || phase == ProgramPhase.EntrySplashdown)
            {
                double altitude = vehicle.Position.Magnitude - _bodies.Get(vehicle.ReferenceBody).Radius;
                return ProgramStatus.Running(Id, ProgramState.Active, phase, ProgramStatusKind.EntryDescent,
                    Spatium.Core.Math.Vector3d.Dot(vehicle.Velocity, vehicle.Position.Normalized), altitude, double.NaN, -1);
            }

            return ProgramStatus.Running(Id, ProgramState.Active, phase, ProgramStatusKind.EntryFlight, memory.RangeError, memory.BankCommand,
                memory.Crossrange, memory.Reversals);
        }

        public ControlInput Step(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, in StepContext context)
        {
            EntryMemory memory = program.Entry;
            if (memory.Phase == ProgramPhase.None)
            {
                memory = _engagement.Start(vehicle, context.Time);
            }

            memory.Mode = input.EntryMode;
            EntryNavigationState navigation = _navigation.Read(vehicle, memory.TargetLatitude, memory.TargetLongitude, context.Time);
            var step = new EntryStep(vehicle, in input, program, in context, in navigation);
            memory.RangeToGo = navigation.RangeToGo;
            memory.Crossrange = navigation.Crossrange;
            if (SkippedOut(vehicle, in memory, in navigation))
            {
                program.Release(ProgramOutcome.SkippedOut, ProgramReport.Of(Id, vehicle.Velocity.Magnitude));
                return input;
            }

            IEntryPhase phase = _phases.Get(memory.Phase);
            bool done = phase.Step(in step, ref memory, out ControlInput command);
            command = phase.FliesBank ? Flown(in command, in input, ref memory, context.DeltaTime) : Lifted(in command, ref memory);
            if (done && program.Engaged)
            {
                memory.Phase = _phases.Next(memory.Phase);
            }

            if (program.Engaged)
            {
                program.Entry = memory;
            }

            return command;
        }

        /// <summary>The bank flown under the pilot's mode (the guidance's command stays in the memory either way).</summary>
        ControlInput Flown(in ControlInput command, in ControlInput input, ref EntryMemory memory, double dt)
        {
            memory.SpinBank = memory.Mode == EntryGuidanceMode.Ballistic ? Spatium.Core.Math.MathD.WrapPi(memory.SpinBank + _settings.SpinRate * dt) : memory.SpinBank;
            memory.FlownBank = memory.Mode == EntryGuidanceMode.Manual ? input.BankAngle
                : memory.Mode == EntryGuidanceMode.Ballistic ? memory.SpinBank
                : memory.BankCommand;
            return command.WithBank(memory.FlownBank);
        }

        static ControlInput Lifted(in ControlInput command, ref EntryMemory memory)
        {
            memory.FlownBank = command.BankAngle;
            return command;
        }

        /// <summary>Captured once, now above the interface and climbing faster than circular speed: a skip-out (brief §D).</summary>
        bool SkippedOut(IVehicleReader vehicle, in EntryMemory memory, in EntryNavigationState navigation)
        {
            if (double.IsNaN(memory.CaptureTime))
            {
                return false;
            }

            CelestialBodyDefinition body = _bodies.Get(vehicle.ReferenceBody);
            double interfaceRadius = body.Radius + body.Atmosphere.Entry.InterfaceAltitude;
            double r = vehicle.Position.Magnitude;
            return r > interfaceRadius && navigation.FlightPathAngle > 0
                   && vehicle.Velocity.SqrMagnitude > body.GravitationalParameter / r;
        }
    }
}

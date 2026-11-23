using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// ENTRY (UX §8.1, §9.3; M5 brief §C–§D, §F): PREP → ARMED → CAPTURE → GUIDED → FINAL → CHUTES → SPLASHDOWN, each a strategy in the
    /// program's phase table. Pure: its memory is <see cref="FlightProgramState.Entry"/>.
    /// <list type="bullet">
    /// <item><b>Modes</b> (<see cref="ControlInput.EntryMode"/>, the pilot's; one strategy each in <see cref="IEntryModeTable"/>): GUIDED flies
    /// the guidance's bank; MANUAL (BANK MAN) the pilot's <see cref="ControlInput.BankAngle"/> while the guidance keeps computing the bank it
    /// would fly (the instruments); SPIN a body-axis roll rate; BACKUP the constant-bank EMS procedure. The modes govern ARMED (before the air
    /// the entry attitude rolls the centre-of-mass offset to the bank: a spin starts in the air), CAPTURE and GUIDED; PREP and FINAL fly lift
    /// up. The bank actually flown moves at the bank rate through every change (<see cref="EntryFlownBank"/>, S5 T9 review C7).</item>
    /// <item><b>Engaged in the air</b> (a take-over and re-engage, S5 T9 review C6): PREP lets the air through at once and ARMED captures, so
    /// the estimates re-converge in CAPTURE's settle; the aim is the one the last run kept (<see cref="FlightProgramState.LastEntryAim"/>), else
    /// the site, else — none known — where the footprint's middle bank lands, set as CAPTURE ends.</item>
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
        readonly IEntryModeTable _modes;
        readonly IEntryCorridorRule _corridor;
        readonly EntryGuidanceSettings _settings;

        public EntryProgram(IEntryEngagement engagement, IEntryNavigation navigation, IBodyCatalog bodies, IReadOnlyList<IEntryPhase> phases,
            IEntryModeTable modes, IEntryCorridorRule corridor, EntryGuidanceSettings settings)
        {
            _engagement = engagement;
            _navigation = navigation;
            _bodies = bodies;
            _phases = new ProgramPhaseTable<IEntryPhase>(Order, phases);
            _modes = modes;
            _corridor = corridor;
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
                return ProgramStatus.Running(Id, ProgramState.Armed, phase, ProgramStatusKind.EntryPrep, memory.InterfaceIn, double.NaN, double.NaN,
                    (int)memory.PrepMissing);
            }

            if (phase == ProgramPhase.EntryChutes || phase == ProgramPhase.EntrySplashdown)
            {
                double altitude = vehicle.Position.Magnitude - _bodies.Get(vehicle.ReferenceBody).Radius;
                return ProgramStatus.Running(Id, ProgramState.Active, phase, ProgramStatusKind.EntryDescent,
                    Spatium.Core.Math.Vector3d.Dot(vehicle.Velocity, vehicle.Position.Normalized), altitude, double.NaN, -1);
            }

            // Gate B7: the bank the program flies (the vehicle's command — the dial's `cmd`), not guidance's own, which BACKUP, BANK MAN and
            // SPIN do not fly.
            return ProgramStatus.Running(Id, ProgramState.Active, phase, ProgramStatusKind.EntryFlight, memory.RangeError, memory.FlownBank,
                memory.Crossrange, memory.Reversals);
        }

        public ControlInput Step(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, in StepContext context)
        {
            EntryMemory memory = program.Entry;
            bool fresh = memory.Phase == ProgramPhase.None;
            if (fresh)
            {
                memory = _engagement.Start(vehicle, program.LastEntryAim, context.Time);
            }

            memory.Mode = input.EntryMode;
            EntryNavigationState navigation = _navigation.Read(vehicle, memory.TargetLatitude, memory.TargetLongitude, context.Time);
            if (fresh)
            {
                // The bank flown starts from the lift's own (a re-engage mid-entry rate-limits from there, not from lift up).
                memory.FlownBank = double.IsNaN(navigation.Bank) ? 0.0 : navigation.Bank;
                if (memory.AimFromHere && !(navigation.Drag >= _settings.CaptureAcceleration))
                {
                    // Before the air takes hold with nothing to aim at, the whole footprint is ahead: its nominal range (UX §7.3).
                    AimNominal(vehicle, ref memory, in navigation);
                    navigation = _navigation.Read(vehicle, memory.TargetLatitude, memory.TargetLongitude, context.Time);
                }
            }

            var step = new EntryStep(vehicle, in input, program, in context, in navigation);
            memory.RangeToGo = navigation.RangeToGo;
            memory.Crossrange = navigation.Crossrange;
            if (SkippedOut(vehicle, in memory, in navigation))
            {
                program.Release(ProgramOutcome.SkippedOut, ProgramReport.Of(Id, vehicle.Velocity.Magnitude));
                program.LastEntryAim = default;
                return input;
            }

            IEntryPhase phase = _phases.Get(memory.Phase);
            bool done = phase.Step(in step, ref memory, out ControlInput command);
            command = phase.FliesBank ? _modes.For(memory.Mode).Fly(in step, in command, ref memory)
                : command.WithBank(EntryFlownBank.Toward(ref memory, command.BankAngle, context.DeltaTime, _settings));
            if (done && program.Engaged)
            {
                memory.Phase = _phases.Next(memory.Phase);
            }

            if (program.Engaged)
            {
                program.Entry = memory;
                program.LastEntryAim = double.IsNaN(memory.TargetLatitude) ? program.LastEntryAim
                    : new EntryAim(vehicle.ReferenceBody, memory.TargetLatitude, memory.TargetLongitude);
            }
            else if (program.Outcome == ProgramOutcome.Completed)
            {
                program.LastEntryAim = default;
            }

            return command;
        }

        /// <summary>The point below flown the body's nominal range along the air-relative heading.</summary>
        void AimNominal(IVehicleReader vehicle, ref EntryMemory memory, in EntryNavigationState navigation)
        {
            CelestialBodyDefinition body = _bodies.Get(vehicle.ReferenceBody);
            EntryFootprint footprint = body.Atmosphere.Entry.Footprint;
            GeodeticCoordinate aim = GreatCircle.Destination(navigation.Below, navigation.Heading, (footprint != null ? footprint.NominalRange : 0.0) / body.Radius);
            memory.TargetLatitude = aim.Latitude;
            memory.TargetLongitude = aim.Longitude;
            memory.AimFromHere = false;
        }

        /// <summary>Captured once, now above the interface and climbing faster than circular speed: a skip-out (brief §D).</summary>
        bool SkippedOut(IVehicleReader vehicle, in EntryMemory memory, in EntryNavigationState navigation)
        {
            if (double.IsNaN(memory.CaptureTime))
            {
                return false;
            }

            CelestialBodyDefinition body = _bodies.Get(vehicle.ReferenceBody);
            double r = vehicle.Position.Magnitude;
            return r > body.Radius + body.Atmosphere.Entry.InterfaceAltitude && navigation.FlightPathAngle > 0
                   && vehicle.Velocity.Magnitude > _corridor.CircularSpeed(body.GravitationalParameter, r);
        }
    }
}

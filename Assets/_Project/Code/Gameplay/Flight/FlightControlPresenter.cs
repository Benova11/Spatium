using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Flight
{
    /// <summary>
    /// Turns the player's flight intents into the active vehicle's <see cref="ControlInput"/> (a value handed to
    /// the simulation, rules §11.1). Holds the commanded throttle, hold mode and the request counters between frames.
    /// <para>The flight computer's programs are not flown here: engaging one sends a counted request (with the ascent's
    /// <see cref="AscentParameters"/>), Core's <see cref="GuidancePhase"/> engages it on the vehicle (<c>VehicleState.Program</c>)
    /// and flies it every fixed step (so the result does not depend on frame rate or warp). While it flies, this presenter reads
    /// the program's command back for the HUD, and every flight key goes through Core's take-over rule
    /// (<see cref="IProgramTakeoverRules"/>): most disengage the program in the same frame and then act; SPACE in EXEC's STAGE
    /// passes to the program as the stage it waits for, and the throttle keys in DESCENT's TERMINAL trim the descent rate.</para>
    /// </summary>
    public sealed class FlightControlPresenter : IFramePresenter, IFlightControlState, IFlightCommands, IAutopilot
    {
        // UX spec §5: Alt+0 off, 1 prograde … 8 target. Index = key; one table, here only.
        static readonly AttitudeMode[] HoldByKey =
        {
            AttitudeMode.Free, AttitudeMode.Prograde, AttitudeMode.Retrograde, AttitudeMode.Normal, AttitudeMode.AntiNormal,
            AttitudeMode.RadialOut, AttitudeMode.RadialIn, AttitudeMode.Manoeuvre, AttitudeMode.HoldDirection,
        };

        readonly IFlightInput _input;
        readonly IControlInputBuffer _buffer;
        readonly IUniverseReader _universe;
        readonly FlightControlSettings _settings;
        readonly IAscentProgramSource _program;
        readonly IFlightComputer _computer;
        readonly IProgramTakeoverRules _takeover;
        readonly IManoeuvreDirection _manoeuvre;
        readonly IProgramSelection _selection;
        readonly ILandingGearReader _gear;
        readonly IEntryControlInput _entry;
        readonly Spatium.Core.Simulation.ISimulationCheckpoints _restores;
        readonly ISystemsControlInput _systems;
        int _restoreCount;

        VehicleId _vehicle;
        int _stageRequests;
        int _programRequests;
        int _trimClicks;
        float _lastThrottleRate;
        Vector3d _holdDirection = Vector3d.UnitZ;
        GearCommand _gearCommand;

        public FlightControlPresenter(IFlightInput input, IControlInputBuffer buffer, IUniverseReader universe, FlightControlSettings settings,
            FlightProgramControls programs, IManoeuvreDirection manoeuvre, IEntryControlInput entry)
        {
            _entry = entry;
            _manoeuvre = manoeuvre;
            _program = programs.Ascent;
            _computer = programs.Computer;
            _takeover = programs.Takeover;
            _selection = programs.Selection;
            _gear = programs.Gear;
            _restores = programs.Restores;
            _systems = programs.Systems;
            _input = input;
            _buffer = buffer;
            _universe = universe;
            _settings = settings;
        }

        public bool AscentEngaged => Engaged(FlightProgramId.Ascent);

        public bool AscentCompleted => _universe.TryGetVehicle(_vehicle, out IVehicleReader vehicle) && !vehicle.Program.Engaged
                                       && vehicle.Program.Outcome == ProgramOutcome.Completed && vehicle.Program.Report.Program == FlightProgramId.Ascent;

        public ProgramOutcome Outcome => _universe.TryGetVehicle(_vehicle, out IVehicleReader vehicle) && !RequestPending(vehicle)
            ? vehicle.Program.Outcome
            : ProgramOutcome.None;

        public ProgramStatus Status => _computer.Status(_vehicle);

        public FlightProgramId Selection => _selection.Current(ContextDefault());

        public void Select(FlightProgramId program) => _selection.Choose(program, ContextDefault());

        public void SelectNext() => _selection.Next(_computer.Programs, ContextDefault());

        /// <summary>The selection by context (UX §6.1): ASCENT on the pad, else Core's default.</summary>
        FlightProgramId ContextDefault() => _universe.TryGetVehicle(_vehicle, out IVehicleReader vehicle) && vehicle.Situation == Situation.Prelaunch
            ? FlightProgramId.Ascent
            : _computer.DefaultSelection(_vehicle);

        public void EngageAscent() => Request(FlightProgramId.Ascent);

        public void Engage(FlightProgramId program) => Request(program);

        public void Disengage()
        {
            if (Engaged(FlightProgramId.None))
            {
                Request(FlightProgramId.None);
            }
        }

        public double ThrottleCommand { get; private set; }

        public AttitudeMode HoldMode { get; private set; } = AttitudeMode.StabilityAssist;

        // Commands from the HUD and scripted runs are the pilot's too: each one hands control back (design §5).
        public void SetThrottle(double throttle)
        {
            Disengage();
            ThrottleCommand = MathD.Clamp01(throttle);
        }

        public void SetHoldMode(AttitudeMode mode)
        {
            Disengage();
            HoldMode = mode;
        }

        public void SetHoldDirection(Vector3d direction)
        {
            Disengage();
            _holdDirection = direction;
            HoldMode = AttitudeMode.HoldDirection;
        }

        public void RequestStage()
        {
            // SPACE from the HUD or a scripted run follows the keyboard's take-over rule: passed to a program that waits for it
            // (EXEC's STAGE), else it hands control back like any other command.
            if (_universe.TryGetVehicle(_vehicle, out IVehicleReader vehicle) && vehicle.Program.Engaged
                && !TakesOver(vehicle.Program.Active, _computer.Status(_vehicle).Phase, PilotInputKind.Stage, true)
                && _buffer.TryRead(_vehicle, out ControlInput effective))
            {
                _stageRequests = effective.StageRequestCount + 1;
                _buffer.Write(_vehicle, effective.WithStageRequestCount(_stageRequests));
                return;
            }

            Disengage();
            _stageRequests++;
        }

        public void Present(float frameSeconds)
        {
            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                return;
            }

            if (vehicle.Id != _vehicle || _restores.RestoreCount != _restoreCount)
            {
                // A new active vehicle, or the same one after a checkpoint restore, starts from its own counters (the buffer's counts are per
                // vehicle and restored with the state): counters left ahead of the state would fire a request nobody pressed.
                _restoreCount = _restores.RestoreCount;
                _vehicle = vehicle.Id;
                _stageRequests = vehicle.LastStageRequestCount;
                _programRequests = vehicle.Program.RequestsConsumed;
                _trimClicks = vehicle.Program.TrimClicksConsumed;
                _gearCommand = GearCommand.None;
                bool buffered = _buffer.TryRead(vehicle.Id, out ControlInput current);
                _entry.Begin(vehicle.Id, buffered, in current);
                _systems.Begin(vehicle.Id);
            }

            FlightInputFrame input = _input.Read();
            // Alt+U / Alt+H / Alt+B / F6 (UX living-vehicle §4): not flight keys — they never take over a program.
            _systems.Update(in input);
            bool entryProgram = vehicle.Program.Engaged && vehicle.Program.Active == FlightProgramId.Entry;
            if (input.ProgramSelect)
            {
                // C: the next program in the PROG list; selecting never engages or disengages (UX §6.1). Under ENTRY: the next mode (§9.3).
                if (entryProgram) _entry.ToggleEntryMode(); else SelectNext();
            }

            // The entry hold steers the bank: Q/E step it there instead of rolling (UX return-and-entry §9.3); under ENTRY they go BANK MAN.
            bool entryHold = (HoldMode == AttitudeMode.Entry && !vehicle.Program.Engaged) || entryProgram;
            _entry.Update(frameSeconds, in input, entryHold, entryProgram);
            bool chuteKeys = input.ChuteDeploy || input.ChuteArmToggle;

            if (input.GearToggle)
            {
                // U (UX §7.2): held until a step has moved the legs' target.
                _gearCommand = LandingGearToggle.Next(vehicle, _gear);
            }
            else if (_gearCommand != GearCommand.None && LandingGearToggle.Next(vehicle, _gear) != _gearCommand)
            {
                _gearCommand = GearCommand.None;
            }

            if (RequestPending(vehicle))
            {
                // A request is on its way to the simulation: leave it in the buffer until a step has acted on it.
                return;
            }

            if (input.AscentToggle)
            {
                // G: the selected program on or off (UX §6.1: the default selection by context; G keeps its ascent meaning on the pad).
                if (vehicle.Program.Engaged) Disengage(); else Request(Selection);
                return;
            }

            if (vehicle.Program.Engaged && FlyProgram(vehicle, in input, chuteKeys))
            {
                return;
            }

            if (input.ThrottleFull)
            {
                ThrottleCommand = 1;
            }
            else if (input.ThrottleCut)
            {
                ThrottleCommand = 0;
            }
            else
            {
                ThrottleCommand = MathD.Clamp01(ThrottleCommand + input.ThrottleRate * _settings.ThrottleRatePerSecond * frameSeconds);
            }

            if (input.Stage)
            {
                _stageRequests++;
            }

            if (input.StabilityToggle)
            {
                HoldMode = HoldMode == AttitudeMode.Free ? AttitudeMode.StabilityAssist : AttitudeMode.Free;
            }

            if (input.HoldSelection >= 0)
            {
                HoldMode = HoldByKey[input.HoldSelection];
            }

            double scale = input.FineControl ? _settings.FineControlScale : 1.0;
            // MNV (planning UX §4.2): hold the next node's remaining Δv vector, supplied fresh every frame.
            Vector3d hold = HoldMode == AttitudeMode.Manoeuvre && _manoeuvre.TryGetDirection(_vehicle, out Vector3d node) ? node : _holdDirection;
            float roll = entryHold ? 0f : input.Roll;
            ControlInput pilot = _entry.Apply(new ControlInput(
                    ThrottleCommand, input.Pitch * scale, input.Yaw * scale, roll * scale, HoldMode, hold, _stageRequests)
                .WithRequestCounts(_programRequests, _trimClicks).WithGear(_gearCommand));
            _buffer.Write(_vehicle, _systems.Apply(in pilot));
        }

        /// <summary>
        /// One frame under a program: the take-over rule for every flight key; SPACE / the throttle keys passed to it where the
        /// rule says so; else the program's command read back for the HUD. False when a key took over (the pilot flies this frame).
        /// </summary>
        bool FlyProgram(IVehicleReader vehicle, in FlightInputFrame input, bool chuteKeys)
        {
            ProgramStatus status = _computer.Status(_vehicle);
            FlightProgramId active = vehicle.Program.Active;
            bool clicked = input.ThrottleRate != 0 && _lastThrottleRate == 0;
            int trim = clicked ? System.Math.Sign(input.ThrottleRate) : 0;
            _lastThrottleRate = input.ThrottleRate;
            // Under ENTRY the roll keys trim the bank (BANK MAN, UX §9.3): only pitch and yaw take over.
            bool bankKeys = active == FlightProgramId.Entry;
            if (TakesOver(active, status.Phase, PilotInputKind.Rotation, input.Pitch != 0 || input.Yaw != 0 || (input.Roll != 0 && !bankKeys))
                || TakesOver(active, status.Phase, PilotInputKind.ThrottleRate, input.ThrottleRate != 0)
                || TakesOver(active, status.Phase, PilotInputKind.ThrottleFull, input.ThrottleFull)
                || TakesOver(active, status.Phase, PilotInputKind.ThrottleCut, input.ThrottleCut)
                || TakesOver(active, status.Phase, PilotInputKind.Stage, input.Stage)
                || TakesOver(active, status.Phase, PilotInputKind.Hold, input.StabilityToggle || input.HoldSelection >= 0))
            {
                // Any flight key the rule does not pass on disengages the program, and acts below in this same frame.
                Request(FlightProgramId.None);
                return false;
            }

            bool read = _buffer.TryRead(_vehicle, out ControlInput effective);
            if (read)
            {
                ThrottleCommand = effective.Throttle;
                HoldMode = effective.AttitudeMode;
                _holdDirection = effective.HoldDirection;
                if (input.Stage)
                {
                    // EXEC's STAGE: the stage it waits for (it never stages by itself).
                    _stageRequests = effective.StageRequestCount + 1;
                    effective = effective.WithStageRequestCount(_stageRequests);
                }
                else
                {
                    _stageRequests = effective.StageRequestCount;
                }

                if (trim != 0)
                {
                    // DESCENT's TERMINAL: one click of descent-rate trim (+ = slower), UX §7.5.
                    effective = effective.WithDescentRateTrim(trim);
                    _trimClicks = effective.DescentTrimClicks;
                }

                if (_gearCommand != GearCommand.None)
                {
                    // U under a program (not a flight key: it does not take over); one step moves the legs' target.
                    effective = effective.WithGear(_gearCommand);
                }

                bool entryKeys = bankKeys && _entry.ProgramChanged;
                if (entryKeys)
                {
                    // The ENTRY mode and the pilot's bank (BANK MAN), with the chute keys.
                    effective = _entry.ApplyProgram(effective);
                }
                else if (chuteKeys)
                {
                    // O / Alt+O under a program (not flight keys: they do not take over).
                    effective = _entry.Apply(effective).WithBank(effective.BankAngle);
                }

                bool systems = _systems.Differs(in effective);
                if (systems)
                {
                    // The dead-band and a wing / antenna command under a program (not flight keys).
                    effective = _systems.Apply(in effective);
                }

                if (input.Stage || trim != 0 || _gearCommand != GearCommand.None || chuteKeys || entryKeys || systems)
                {
                    _buffer.Write(_vehicle, effective);
                }
            }

            return true;
        }

        bool TakesOver(FlightProgramId program, ProgramPhase phase, PilotInputKind kind, bool pressed) =>
            pressed && _takeover.Response(program, phase, kind) == TakeoverResponse.Disengage;

        /// <summary>Sends a flight-computer request (engage <paramref name="program"/>, or take over for None) on the vehicle's input.</summary>
        void Request(FlightProgramId program)
        {
            if (!_universe.TryGetVehicle(_vehicle, out IVehicleReader vehicle))
            {
                return;
            }

            _buffer.TryRead(_vehicle, out ControlInput current);
            ControlInput baseline = current.WithRequestCounts(System.Math.Max(_programRequests, vehicle.Program.RequestsConsumed), _trimClicks);
            ControlInput request = program == FlightProgramId.Ascent ? baseline.WithAscent(_program.Program)
                : program == FlightProgramId.None ? baseline.DisengagedByPilot()
                : baseline.WithProgram(program);
            _programRequests = request.ProgramRequestCount;
            _buffer.Write(_vehicle, request);
        }

        /// <summary>True while a sent request has not been acted on by a step yet.</summary>
        bool RequestPending(IVehicleReader vehicle) => _programRequests > vehicle.Program.RequestsConsumed;

        /// <summary>
        /// True when <paramref name="program"/> flies the active vehicle (or <see cref="FlightProgramId.None"/>: any program), or a
        /// request to engage it is on its way.
        /// </summary>
        bool Engaged(FlightProgramId program)
        {
            if (!_universe.TryGetVehicle(_vehicle, out IVehicleReader vehicle))
            {
                return false;
            }

            if (RequestPending(vehicle) && _buffer.TryRead(_vehicle, out ControlInput pending))
            {
                return pending.ProgramRequest != FlightProgramId.None && (program == FlightProgramId.None || pending.ProgramRequest == program);
            }

            return vehicle.Program.Engaged && (program == FlightProgramId.None || vehicle.Program.Active == program);
        }
    }
}

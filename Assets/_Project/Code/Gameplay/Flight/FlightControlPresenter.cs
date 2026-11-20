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
    /// the simulation, rules §11.1). Holds the commanded throttle, hold mode and stage count between frames.
    /// <para>The ascent program is not flown here: engaging it writes the input with the program's
    /// <see cref="AscentParameters"/> attached, and Core's <see cref="GuidancePhase"/> runs the guidance every fixed step
    /// (so the result does not depend on frame rate or warp). While it flies, this presenter only reads the effective
    /// command back for the HUD; when the program completes it disengages itself in the buffer and
    /// <see cref="AscentCompleted"/> turns true.</para>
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
        readonly IManoeuvreDirection _manoeuvre;

        VehicleId _vehicle;
        int _stageRequests;
        Vector3d _holdDirection = Vector3d.UnitZ;
        bool _programWritten;

        public FlightControlPresenter(IFlightInput input, IControlInputBuffer buffer, IUniverseReader universe, FlightControlSettings settings,
            IAscentProgramSource program, IManoeuvreDirection manoeuvre)
        {
            _manoeuvre = manoeuvre;
            _input = input;
            _buffer = buffer;
            _universe = universe;
            _settings = settings;
            _program = program;
        }

        public bool AscentEngaged { get; private set; }

        public bool AscentCompleted { get; private set; }

        public AscentOutcome AscentOutcome { get; private set; }

        public void EngageAscent()
        {
            AscentEngaged = true;
            AscentCompleted = false;
            AscentOutcome = AscentOutcome.None;
            _programWritten = false;
        }

        public void Disengage()
        {
            AscentEngaged = false;
            _programWritten = false;
            // Take the program off the vehicle now, so no further step flies it.
            if (_buffer.TryRead(_vehicle, out ControlInput effective) && effective.AscentEngaged)
            {
                _buffer.Write(_vehicle, effective.WithAscent(null));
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
            Disengage();
            _stageRequests++;
        }

        public void Present(float frameSeconds)
        {
            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                return;
            }

            if (vehicle.Id != _vehicle)
            {
                // A new active vehicle starts from its own counters (the buffer's count is per vehicle).
                _vehicle = vehicle.Id;
                _stageRequests = vehicle.LastStageRequestCount;
            }

            FlightInputFrame input = _input.Read();
            if (input.AscentToggle)
            {
                // G: guidance on or off (UX spec §5).
                if (AscentEngaged) Disengage(); else EngageAscent();
            }

            // The ascent program flies until the pilot presses any flight key: that disengages it, and the key then
            // acts below in this same frame (a Stage press is never lost).
            if (AscentEngaged && PilotTakesOver(input))
            {
                Disengage();
            }

            if (AscentEngaged && FlyAscent())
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
            _buffer.Write(_vehicle, new ControlInput(
                ThrottleCommand, input.Pitch * scale, input.Yaw * scale, input.Roll * scale, HoldMode, hold, _stageRequests));
        }

        /// <summary>Any discrete or continuous flight key (not fine control, a modifier) is the pilot taking over.</summary>
        static bool PilotTakesOver(in FlightInputFrame input) =>
            input.Pitch != 0 || input.Yaw != 0 || input.Roll != 0 || input.ThrottleRate != 0 || input.ThrottleFull || input.ThrottleCut
            || input.Stage || input.StabilityToggle || input.HoldSelection >= 0;

        /// <summary>
        /// One frame of the engaged program: the first frame hands it to the simulation, later ones read its effective
        /// command back. False once the program has disengaged itself, with the program's last command kept as the pilot's:
        /// completed when Core says so (<see cref="ControlInput.AscentOutcome"/>: orbit reached, engines stopped); otherwise the
        /// outcome says why it let go (broke up, ascent stages spent, orbit missed) and <see cref="AscentOutcome"/> reports it.
        /// </summary>
        bool FlyAscent()
        {
            if (!_programWritten)
            {
                _buffer.Write(_vehicle, new ControlInput(ThrottleCommand, 0, 0, 0, HoldMode, _holdDirection, _stageRequests)
                    .WithAscent(_program.Program));
                _programWritten = true;
                return true;
            }

            bool read = _buffer.TryRead(_vehicle, out ControlInput effective);
            if (read)
            {
                ThrottleCommand = effective.Throttle;
                HoldMode = effective.AttitudeMode;
                _holdDirection = effective.HoldDirection;
                _stageRequests = effective.StageRequestCount;
            }

            if (read && effective.AscentEngaged)
            {
                return true;
            }

            AscentEngaged = false;
            AscentOutcome = read ? effective.AscentOutcome : AscentOutcome.None;
            AscentCompleted = AscentOutcome == AscentOutcome.Completed;
            _programWritten = false;
            return false;
        }
    }
}

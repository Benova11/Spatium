using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Flight
{
    /// <summary>
    /// Turns the player's flight intents into the active vehicle's <see cref="ControlInput"/> (a value handed to
    /// the simulation, rules §11.1). Holds the commanded throttle, hold mode and stage count between frames.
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
        readonly IAscentGuidance _ascentGuidance;
        AscentParameters _ascent;

        VehicleId _vehicle;
        int _stageRequests;
        Vector3d _holdDirection = Vector3d.UnitZ;

        public FlightControlPresenter(IFlightInput input, IControlInputBuffer buffer, IUniverseReader universe, FlightControlSettings settings, IAscentGuidance ascentGuidance)
        {
            _input = input;
            _buffer = buffer;
            _universe = universe;
            _settings = settings;
            _ascentGuidance = ascentGuidance;
        }

        public bool AscentEngaged { get; private set; }

        public void EngageAscent()
        {
            _ascent = _settings.AscentProgram;
            AscentEngaged = true;
        }

        public void Disengage() => AscentEngaged = false;

        public double ThrottleCommand { get; private set; }

        public AttitudeMode HoldMode { get; private set; } = AttitudeMode.StabilityAssist;

        public void SetThrottle(double throttle) => ThrottleCommand = MathD.Clamp01(throttle);

        public void SetHoldMode(AttitudeMode mode) => HoldMode = mode;

        public void SetHoldDirection(Vector3d direction)
        {
            _holdDirection = direction;
            HoldMode = AttitudeMode.HoldDirection;
        }

        public void RequestStage() => _stageRequests++;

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
                _stageRequests = _buffer.TryRead(_vehicle, out ControlInput existing) ? existing.StageRequestCount : 0;
            }

            FlightInputFrame input = _input.Read();
            if (input.AscentToggle)
            {
                // G: guidance on or off (UX spec §5).
                if (AscentEngaged) Disengage(); else EngageAscent();
            }

            if (AscentEngaged)
            {
                // The ascent program flies; any manual attitude or throttle key hands control back to the pilot.
                bool pilotTakesOver = input.Pitch != 0 || input.Yaw != 0 || input.Roll != 0 || input.ThrottleCut || input.ThrottleRate != 0;
                if (!pilotTakesOver)
                {
                    ControlInput guided = _ascentGuidance.Guide(vehicle, _ascent);
                    ThrottleCommand = guided.Throttle;
                    HoldMode = guided.AttitudeMode;
                    _holdDirection = guided.HoldDirection;
                    _stageRequests = guided.StageRequestCount;
                    _buffer.Write(_vehicle, guided);
                    return;
                }

                AscentEngaged = false;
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
            _buffer.Write(_vehicle, new ControlInput(
                ThrottleCommand, input.Pitch * scale, input.Yaw * scale, input.Roll * scale, HoldMode, _holdDirection, _stageRequests));
        }
    }
}

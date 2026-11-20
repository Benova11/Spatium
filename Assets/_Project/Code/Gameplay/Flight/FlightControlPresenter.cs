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
        readonly IOrbitReader _orbits;
        readonly IVehicleTelemetry _telemetry;
        AscentParameters _ascent;

        VehicleId _vehicle;
        int _stageRequests;
        Vector3d _holdDirection = Vector3d.UnitZ;

        public FlightControlPresenter(IFlightInput input, IControlInputBuffer buffer, IUniverseReader universe, FlightControlSettings settings,
            IAscentGuidance ascentGuidance, IOrbitReader orbits, IVehicleTelemetry telemetry)
        {
            _input = input;
            _buffer = buffer;
            _universe = universe;
            _settings = settings;
            _ascentGuidance = ascentGuidance;
            _orbits = orbits;
            _telemetry = telemetry;
        }

        public bool AscentEngaged { get; private set; }

        public bool AscentCompleted { get; private set; }

        public void EngageAscent()
        {
            _ascent = _settings.AscentProgram;
            AscentEngaged = true;
            AscentCompleted = false;
        }

        public void Disengage() => AscentEngaged = false;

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
            if (AscentEngaged && !PilotTakesOver(input) && FlyAscent(vehicle))
            {
                return;
            }

            AscentEngaged = false;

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

        /// <summary>Any discrete or continuous flight key (not fine control, a modifier) is the pilot taking over.</summary>
        static bool PilotTakesOver(in FlightInputFrame input) =>
            input.Pitch != 0 || input.Yaw != 0 || input.Roll != 0 || input.ThrottleRate != 0 || input.ThrottleFull || input.ThrottleCut
            || input.Stage || input.StabilityToggle || input.HoldSelection >= 0;

        /// <summary>How far below the target the periapsis may be for the program to call the orbit reached, metres.</summary>
        const double OrbitReachedTolerance = 2000.0;

        /// <summary>
        /// One frame of the ascent program. False once the program reports the orbit reached (target periapsis reached,
        /// its throttle closed and the engines spooled down): it has finished, and the caller disengages it with the
        /// vehicle coasting.
        /// </summary>
        bool FlyAscent(IVehicleReader vehicle)
        {
            ControlInput guided = _ascentGuidance.Guide(vehicle, _ascent);
            ThrottleCommand = guided.Throttle;
            HoldMode = guided.AttitudeMode;
            _holdDirection = guided.HoldDirection;
            _stageRequests = guided.StageRequestCount;
            _buffer.Write(_vehicle, guided);

            // Closed means the engines have spooled down too (thrust 0), so the orbit the program hands over is final.
            bool orbitReached = guided.Throttle <= 0 && vehicle.Situation != Situation.Prelaunch
                                && _orbits.TryGet(vehicle.Id, out OrbitReadout orbit)
                                && orbit.Orbit.PeriapsisAltitude >= _ascent.TargetAltitude - OrbitReachedTolerance
                                && _telemetry.TryGet(vehicle.Id, out VehicleTelemetrySnapshot telemetry) && telemetry.Thrust <= 0;
            if (orbitReached)
            {
                AscentCompleted = true;
            }

            return !orbitReached;
        }
    }
}

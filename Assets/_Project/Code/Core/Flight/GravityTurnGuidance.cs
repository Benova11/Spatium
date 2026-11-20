using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// Ascent to a circular orbit through the atmosphere as a pure function of the vehicle's state (no memory of its own;
    /// max-Q so far is the vehicle's own <see cref="IVehicleReader.MaxDynamicPressure"/>), with
    /// <see cref="AttitudeMode.HoldDirection"/> steering. Run every fixed step by <see cref="GuidancePhase"/>.
    /// <list type="number">
    /// <item>Pad: throttle up and stage until an engine is lit; release (the next stage) once the thrust can lift the
    /// vehicle (thrust-to-weight ≥ <see cref="ReleaseThrustToWeight"/> or fully spooled).</item>
    /// <item>Vertical rise, then the pitch kick, then the gravity turn on the air-relative prograde (zero angle of
    /// attack; the air co-rotates with the body) — see <see cref="AscentParameters"/> — until the handover.</item>
    /// <item>Closed loop (PEG-lite, continuous burn, no coast): with a_T the commanded thrust acceleration and t_go the
    /// burn time to gain √(μ/r) − v_h over the remaining stages (rocket equation per stage, acceleration limit honoured;
    /// see <see cref="TimeToGo"/>), the vertical command a_v = 6(h_t − h)/t_go² − 4ḣ/t_go + μ/r² − v_h²/r (a vertical
    /// acceleration linear in time that brings h to h_t with ḣ = 0 when v_h reaches circular speed), nose elevation
    /// sin θ = clamp(a_v/a_T, −1, 1) along the horizontal velocity. While no engine is lit (the separation gap) the nose
    /// holds where it points.</item>
    /// <item>In flight (kick, gravity turn, closed loop) the command is never further than
    /// <see cref="AscentParameters.SteeringErrorLimit"/> from where the nose points: the kick becomes a ramp and the
    /// hand-over a smooth turn, at a bounded gimbal side load (the stack's bending).</item>
    /// <item>Cut-off: throttle 0 once v_h plus what the engines still add while they spool down
    /// (<see cref="VehicleTelemetrySnapshot.ShutdownDeltaV"/>, which decays to 0 by itself) reaches √(μ/r), or the
    /// periapsis is within <see cref="CutoffMargin"/> of the target. Once the throttle is closed it stays closed while the
    /// engines are still producing thrust (no chatter, no re-light during the tail-off) and while the periapsis is within
    /// <see cref="AscentParameters.OrbitTolerance"/> of the target (done: <see cref="IsComplete"/>).</item>
    /// </list>
    /// Throttle: the smaller of min(1, a_max·m/F_vac) (the acceleration limit) and the max-Q bucket — full below
    /// <see cref="BucketStart"/>·q_max, falling linearly to the engines' minimum at q_max — never below the lit engines'
    /// minimum throttle (then the limit gives way, not the engine). Staging: request the next stage
    /// (<see cref="IVehicleReader.LastStageRequestCount"/> + 1) when no engine is lit or able to relight, or when the next
    /// activation is a pure jettison (<see cref="StageActivation.IsPureJettison"/>), the vehicle is above
    /// <see cref="AscentParameters.JettisonAltitude"/> and the dynamic pressure under
    /// <see cref="AscentParameters.JettisonDynamicPressure"/>.
    /// </summary>
    public sealed class GravityTurnGuidance : IAscentGuidance
    {
        /// <summary>The pad release waits for this thrust-to-weight (or a fully spooled engine).</summary>
        public const double ReleaseThrustToWeight = 1.2;

        /// <summary>The bucket starts throttling down at this fraction of the dynamic-pressure limit.</summary>
        public const double BucketStart = 0.8;

        /// <summary>While burning, a periapsis this close to the target cuts the engines off, m.</summary>
        const double CutoffMargin = 500.0;

        /// <summary>The closed loop's time-to-go floor, s (its gains grow as 1/t_go² near cut-off).</summary>
        const double MinTimeToGo = 5.0;

        readonly IUniverseReader _universe;
        readonly IOrbitReader _orbits;
        readonly IVehicleTelemetry _telemetry;
        readonly IBodyFrames _frames;
        readonly IBodyCatalog _catalog;
        readonly IVehicleModuleQuery _modules;
        readonly IStageStack _stages;
        readonly StageSummary[] _stageBuffer = new StageSummary[8];

        public GravityTurnGuidance(
            IUniverseReader universe,
            IOrbitReader orbits,
            IVehicleTelemetry telemetry,
            IBodyFrames frames,
            IBodyCatalog catalog,
            IVehicleModuleQuery modules,
            IStageStack stages)
        {
            _universe = universe;
            _orbits = orbits;
            _telemetry = telemetry;
            _frames = frames;
            _catalog = catalog;
            _modules = modules;
            _stages = stages;
        }

        public bool IsComplete(IVehicleReader vehicle, AscentParameters parameters) =>
            vehicle.Situation != Situation.Prelaunch
            && vehicle.Throttle <= 0
            && _telemetry.TryGet(vehicle.Id, out VehicleTelemetrySnapshot telemetry) && telemetry.Thrust <= 0
            && _orbits.TryGet(vehicle.Id, out OrbitReadout orbit) && Reached(in orbit, parameters, parameters.OrbitTolerance);

        public ControlInput Guide(IVehicleReader vehicle, AscentParameters parameters)
        {
            if (!_orbits.TryGet(vehicle.Id, out OrbitReadout orbit) || !_telemetry.TryGet(vehicle.Id, out VehicleTelemetrySnapshot telemetry))
            {
                return default;
            }

            IReadOnlyList<IPartReader> parts = vehicle.Parts;
            int last = vehicle.LastStageRequestCount;
            bool stagesLeft = vehicle.CurrentStage < vehicle.StageCount;
            bool lit = _modules.AnyEngineIgnited(parts);
            double dynamicPressure = orbit.Local.Air.DynamicPressure;
            double throttle = BurnThrottle(in telemetry, parameters, _modules.MinimumThrottle(parts), dynamicPressure);

            double time = _universe.Time;
            Vector3d r = vehicle.Position;
            Vector3d v = vehicle.Velocity;
            QuaternionD local = _frames.LocalFrameToInertial(vehicle.ReferenceBody, _frames.ToGeodetic(vehicle.ReferenceBody, r, time), time);
            Vector3d up = local.Rotate(Vector3d.UnitZ);

            if (vehicle.Situation == Situation.Prelaunch)
            {
                bool release = _modules.IsClamped(parts) && (telemetry.ThrustToWeight >= ReleaseThrustToWeight || telemetry.Thrust >= 0.999 * throttle * telemetry.MaxThrust);
                bool stage = stagesLeft && (!lit || release);
                return Input(throttle, up, stage ? last + 1 : last);
            }

            double mu = _catalog.Get(vehicle.ReferenceBody).GravitationalParameter;
            double radius = r.Magnitude;
            double altitude = orbit.Local.Altitude;
            double verticalSpeed = Vector3d.Dot(v, up);
            Vector3d horizontal = v - up * verticalSpeed;
            double horizontalSpeed = horizontal.Magnitude;
            double circularSpeed = System.Math.Sqrt(mu / radius);

            // Closed: hold it closed through the tail-off, and while the orbit is reached (done). Burning: cut off at
            // circular speed less the tail-off still to come, or with the periapsis at the target.
            bool closed = vehicle.Throttle <= 0;
            if (closed && (telemetry.Thrust > 0 || Reached(in orbit, parameters, parameters.OrbitTolerance)))
            {
                return Input(0.0, v, last);
            }

            if (Reached(in orbit, parameters, CutoffMargin) || horizontalSpeed + telemetry.ShutdownDeltaV >= circularSpeed)
            {
                return Input(0.0, v, last);
            }

            bool wantsStage = stagesLeft &&
                              ((!lit && !_modules.AnyEngineRestartable(parts)) ||
                               (lit && altitude >= parameters.JettisonAltitude && dynamicPressure <= parameters.JettisonDynamicPressure
                                && _stages.Next(vehicle.Id).IsPureJettison));
            int request = wantsStage ? last + 1 : last;

            bool pastMaxQ = vehicle.MaxDynamicPressure.DynamicPressure >= parameters.HandoverDynamicPressure && dynamicPressure < parameters.HandoverDynamicPressure;
            if (altitude < parameters.HandoverAltitude && !pastMaxQ)
            {
                return Input(throttle, Limited(vehicle.Attitude.Rotate(Vector3d.UnitZ), GravityTurn(local, in orbit, parameters), parameters.SteeringErrorLimit), request);
            }

            double thrustAcceleration = telemetry.Mass > 0 ? throttle * telemetry.MaxThrust / telemetry.Mass : 0;
            if (!(thrustAcceleration > 0))
            {
                // The separation gap: nothing lit yet; hold the nose where it points until the next engine lights.
                return Input(throttle, vehicle.Attitude.Rotate(Vector3d.UnitZ), request);
            }

            Vector3d along = horizontalSpeed > 1e-3 ? horizontal / horizontalSpeed : Azimuth(local, parameters.LaunchAzimuth);
            double timeToGo = System.Math.Max(TimeToGo(vehicle.Id, circularSpeed - horizontalSpeed, parameters.MaxAcceleration), MinTimeToGo);
            double vertical = 6.0 * (parameters.TargetAltitude - altitude) / (timeToGo * timeToGo) - 4.0 * verticalSpeed / timeToGo
                              + mu / (radius * radius) - horizontalSpeed * horizontalSpeed / radius;
            double sinPitch = MathD.Clamp(vertical / thrustAcceleration, -1, 1);
            Vector3d command = up * sinPitch + along * System.Math.Sqrt(1.0 - sinPitch * sinPitch);
            return Input(throttle, Limited(vehicle.Attitude.Rotate(Vector3d.UnitZ), command, parameters.SteeringErrorLimit), request);
        }

        /// <summary><paramref name="command"/>, or, if it is further than <paramref name="limit"/> from the nose, the direction that far from the nose toward it.</summary>
        static Vector3d Limited(Vector3d nose, Vector3d command, double limit)
        {
            double angle = Vector3d.Angle(nose, command);
            if (!(angle > limit))
            {
                return command;
            }

            Vector3d across = command - nose * Vector3d.Dot(command, nose);
            double length = across.Magnitude;
            return length > 1e-12 ? nose * System.Math.Cos(limit) + across * (System.Math.Sin(limit) / length) : command;
        }

        static bool Reached(in OrbitReadout orbit, AscentParameters parameters, double tolerance) =>
            orbit.Orbit.IsClosed && orbit.Orbit.PeriapsisAltitude >= parameters.TargetAltitude - tolerance;

        /// <summary>
        /// Vertical below the pitch-over speed; then the kick (the nose <see cref="AscentParameters.PitchKick"/> from the
        /// vertical on the launch azimuth) until the air-relative velocity has tilted as far; then the air-relative prograde.
        /// </summary>
        static Vector3d GravityTurn(QuaternionD local, in OrbitReadout orbit, AscentParameters parameters)
        {
            Vector3d up = local.Rotate(Vector3d.UnitZ);
            Vector3d air = orbit.Local.Air.AirVelocity;
            double speed = orbit.Local.Air.AirSpeed;
            if (speed < parameters.PitchOverSpeed || !(speed > 0))
            {
                return up;
            }

            Vector3d prograde = air / speed;
            double tilt = System.Math.Acos(MathD.Clamp(Vector3d.Dot(prograde, up), -1, 1));
            if (tilt >= parameters.PitchKick)
            {
                return prograde;
            }

            return up * System.Math.Cos(parameters.PitchKick) + Azimuth(local, parameters.LaunchAzimuth) * System.Math.Sin(parameters.PitchKick);
        }

        /// <summary>
        /// Burn time to gain <paramref name="deltaV"/> over the vehicle's remaining stages in firing order
        /// (<see cref="IStageStack"/>): in each, the rocket equation at full throttle until the acceleration reaches the
        /// limit, then at the limit. Beyond the last stage the remainder is flown at the limit.
        /// </summary>
        double TimeToGo(VehicleId id, double deltaV, double maxAcceleration)
        {
            int count = _stages.Compute(id, _stageBuffer);
            double time = 0;
            for (int k = 0; k < count && deltaV > 0; k++)
            {
                StageSummary stage = _stageBuffer[k];
                double exhaust = stage.ExhaustVelocity;
                if (!(exhaust > 0) || !(stage.BurnTime > 0) || !(stage.DeltaV > 0) || double.IsInfinity(stage.DeltaV))
                {
                    continue;
                }

                double tau = stage.BurnTime / (1.0 - System.Math.Exp(-stage.DeltaV / exhaust));
                double share = System.Math.Min(deltaV, stage.DeltaV);
                time += StageTime(share, exhaust / tau, exhaust, tau, maxAcceleration);
                deltaV -= share;
            }

            return time + System.Math.Max(0.0, deltaV) / maxAcceleration;
        }

        /// <summary>
        /// Time to gain <paramref name="deltaV"/> on one stage starting at full-throttle acceleration <paramref name="start"/>:
        /// t = τ(1 − e^(−Δv/v_e)) (τ = m/ṁ) until the acceleration reaches the limit, then Δv/a_max.
        /// </summary>
        static double StageTime(double deltaV, double start, double exhaust, double tau, double maxAcceleration)
        {
            if (start >= maxAcceleration)
            {
                return deltaV / maxAcceleration;
            }

            double untilLimit = exhaust * System.Math.Log(maxAcceleration / start);
            return deltaV <= untilLimit
                ? tau * (1.0 - System.Math.Exp(-deltaV / exhaust))
                : tau * (1.0 - start / maxAcceleration) + (deltaV - untilLimit) / maxAcceleration;
        }

        /// <summary>
        /// The smaller of the acceleration limit min(1, a_max·m/F_vac) and the max-Q bucket, raised to the lit engines'
        /// minimum throttle; 1 when none is lit.
        /// </summary>
        static double BurnThrottle(in VehicleTelemetrySnapshot telemetry, AscentParameters parameters, double minimumThrottle, double dynamicPressure)
        {
            if (!(telemetry.MaxThrust > 0))
            {
                return 1.0;
            }

            double limited = MathD.Clamp01(parameters.MaxAcceleration * telemetry.Mass / telemetry.MaxThrust);
            double start = BucketStart * parameters.MaxDynamicPressure;
            double depth = MathD.Clamp01((dynamicPressure - start) / (parameters.MaxDynamicPressure - start));
            double bucket = 1.0 - depth * (1.0 - minimumThrottle);
            return System.Math.Max(System.Math.Min(limited, bucket), minimumThrottle);
        }

        static Vector3d Azimuth(QuaternionD local, double azimuth) =>
            local.Rotate(Vector3d.UnitX) * System.Math.Sin(azimuth) + local.Rotate(Vector3d.UnitY) * System.Math.Cos(azimuth);

        static ControlInput Input(double throttle, Vector3d direction, int stageRequest) =>
            new ControlInput(throttle, 0, 0, 0, AttitudeMode.HoldDirection, direction.Normalized, stageRequest);
    }
}

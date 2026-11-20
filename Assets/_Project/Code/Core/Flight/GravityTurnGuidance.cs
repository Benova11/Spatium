using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// Ascent to a circular orbit as a pure function of the vehicle's state (no memory of its own), with
    /// <see cref="AttitudeMode.HoldDirection"/> steering:
    /// <list type="number">
    /// <item>Pad: throttle up and stage until an engine is lit; release (the next stage) once the thrust can lift the
    /// vehicle (thrust-to-weight ≥ <see cref="ReleaseThrustToWeight"/> or fully spooled).</item>
    /// <item>Open loop: vertical, then the <see cref="AscentParameters"/> pitch program on the launch azimuth, up to the
    /// handover altitude.</item>
    /// <item>Closed loop (PEG-lite, continuous burn, no coast): with a_T the commanded thrust acceleration and t_go the
    /// burn time to gain √(μ/r) − v_h over the remaining stages (rocket equation per stage, acceleration limit honoured;
    /// see <see cref="TimeToGo"/>), the vertical command a_v = 6(h_t − h)/t_go² − 4ḣ/t_go + μ/r² − v_h²/r (a vertical
    /// acceleration linear in time that brings h to h_t with ḣ = 0 when v_h reaches circular speed), nose elevation
    /// sin θ = clamp(a_v/a_T, −1, 1) along the horizontal velocity. While no engine is lit (the separation gap) the nose
    /// holds where it points.</item>
    /// <item>Cut-off: throttle 0 once v_h ≥ √(μ/r) or the periapsis is within <see cref="CutoffMargin"/> of the target, and
    /// kept closed while the orbit's periapsis is within <see cref="OrbitTolerance"/> of the target (the done state).</item>
    /// </list>
    /// Staging: request the next stage (<see cref="IVehicleReader.LastStageRequestCount"/> + 1) when no engine is lit or
    /// able to relight, or when the next activation is a pure jettison (<see cref="StageActivation.IsPureJettison"/>) and
    /// the vehicle is above <see cref="AscentParameters.JettisonAltitude"/>. Throttle: min(1, a_max·m/F_vac) over the lit
    /// engines, never below their minimum throttle (then the acceleration exceeds the limit: the limit gives way, not the
    /// engine — Propulsion would raise the command anyway).
    /// </summary>
    public sealed class GravityTurnGuidance : IAscentGuidance
    {
        /// <summary>The pad release waits for this thrust-to-weight (or a fully spooled engine).</summary>
        public const double ReleaseThrustToWeight = 1.2;

        /// <summary>Once the periapsis is within this of the target the ascent is done, m.</summary>
        public const double OrbitTolerance = 10000.0;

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
            double throttle = BurnThrottle(in telemetry, parameters, _modules.MinimumThrottle(parts));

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

            // Burning: cut off at circular speed or with the periapsis at the target. Cut off: stay done while the periapsis
            // is within the tolerance (the commanded throttle on the vehicle tells the two apart; no memory here).
            double margin = vehicle.Throttle > 0 ? CutoffMargin : OrbitTolerance;
            bool inOrbit = orbit.Orbit.IsClosed && orbit.Orbit.PeriapsisAltitude >= parameters.TargetAltitude - margin;
            // Cut off early by what the engines still deliver while they spool down, so the tail-off lands on circular speed.
            double tailOff = vehicle.Throttle > 0 ? telemetry.ShutdownDeltaV : 0.0;
            if (inOrbit || horizontalSpeed + tailOff >= circularSpeed)
            {
                return Input(0.0, v, last);
            }

            bool wantsStage = stagesLeft &&
                              ((!lit && !_modules.AnyEngineRestartable(parts)) ||
                               (lit && altitude >= parameters.JettisonAltitude && _stages.Next(vehicle.Id).IsPureJettison));
            int request = wantsStage ? last + 1 : last;

            Vector3d direction;
            if (altitude < parameters.HandoverAltitude)
            {
                direction = OpenLoop(local, in orbit, parameters);
            }
            else
            {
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
                direction = up * sinPitch + along * System.Math.Sqrt(1.0 - sinPitch * sinPitch);
            }

            return Input(throttle, direction, request);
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

        /// <summary>min(1, a_max·m/F_vac) for the lit engines, raised to their minimum throttle; 1 when none is lit.</summary>
        static double BurnThrottle(in VehicleTelemetrySnapshot telemetry, AscentParameters parameters, double minimumThrottle)
        {
            if (!(telemetry.MaxThrust > 0))
            {
                return 1.0;
            }

            double limited = MathD.Clamp01(parameters.MaxAcceleration * telemetry.Mass / telemetry.MaxThrust);
            return System.Math.Max(limited, minimumThrottle);
        }

        static Vector3d OpenLoop(QuaternionD local, in OrbitReadout orbit, AscentParameters parameters)
        {
            Vector3d up = local.Rotate(Vector3d.UnitZ);
            double elevation = 0.5 * System.Math.PI;
            if (orbit.Local.SurfaceSpeed >= parameters.PitchOverSpeed)
            {
                double f = MathD.Clamp01(orbit.Local.Altitude / parameters.TurnEndAltitude);
                elevation -= (0.5 * System.Math.PI - parameters.FinalPitch) * System.Math.Pow(f, parameters.TurnShape);
            }

            return up * System.Math.Sin(elevation) + Azimuth(local, parameters.LaunchAzimuth) * System.Math.Cos(elevation);
        }

        static Vector3d Azimuth(QuaternionD local, double azimuth) =>
            local.Rotate(Vector3d.UnitX) * System.Math.Sin(azimuth) + local.Rotate(Vector3d.UnitY) * System.Math.Cos(azimuth);

        static ControlInput Input(double throttle, Vector3d direction, int stageRequest) =>
            new ControlInput(throttle, 0, 0, 0, AttitudeMode.HoldDirection, direction.Normalized, stageRequest);
    }
}

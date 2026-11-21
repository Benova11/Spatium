using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// Ascent to a circular orbit through the atmosphere, with <see cref="AttitudeMode.HoldDirection"/> steering, as a pure
    /// function of the vehicle's state and the program's memory (<see cref="FlightProgramState.Guidance"/>; max-Q so far
    /// is the vehicle's own <see cref="IVehicleReader.MaxDynamicPressure"/>). Run every fixed step by <see cref="AscentProgram"/>.
    /// <list type="number">
    /// <item>Pad: throttle up and stage until an engine is lit; release (the next stage) once the thrust can lift the
    /// vehicle (thrust-to-weight ≥ <see cref="AscentParameters.ReleaseThrustToWeight"/> or fully spooled).</item>
    /// <item>Open loop: vertical rise, then the pitch kick, then the gravity turn on the air-relative prograde (zero angle
    /// of attack; the air co-rotates with the body) — see <see cref="AscentParameters"/> — until the hand-over.</item>
    /// <item>Closed loop: powered explicit guidance (<see cref="IAscentInsertion"/>, flight-dynamics brief §A) to the circular
    /// target orbit over the stages up to the payload marker. Until its solution has converged (and through a staging gap
    /// before it has) the nose holds the gravity turn's prograde; once converged, the solution's thrust direction (held
    /// through gaps and the terminal freeze). It cuts the engines off; the throttle then stays closed through the tail-off.</item>
    /// <item>In flight the command is never further than <see cref="AscentParameters.SteeringErrorLimit"/> from where the
    /// nose points: the kick becomes a ramp and the hand-over a smooth turn, at a bounded gimbal side load (the stack's
    /// bending).</item>
    /// </list>
    /// Throttle: the smaller of min(1, a_max·m/F_vac) (the acceleration limit) and the max-Q bucket — full below
    /// <see cref="AscentParameters.BucketStart"/>·q_max, falling linearly to the engines' minimum at q_max — never below the
    /// lit engines' minimum throttle (then the limit gives way, not the engine). Staging: request the next stage
    /// (<see cref="IVehicleReader.LastStageRequestCount"/> + 1) when no engine is lit or able to relight, or when the next
    /// activation is a pure jettison (<see cref="StageActivation.IsPureJettison"/>), the vehicle is above
    /// <see cref="AscentParameters.JettisonAltitude"/> and the dynamic pressure under
    /// <see cref="AscentParameters.JettisonDynamicPressure"/> — <b>never an activation beyond the payload marker</b>
    /// (<see cref="IVehicleReader.AscentStageLimit"/>). With those spent, no engine lit or able to relight and the thrust
    /// gone, short of orbit, the program lets go (<see cref="ProgramOutcome.AscentStagesSpent"/>); cut off with the engines
    /// stopped and the orbit not reached, it lets go too (<see cref="ProgramOutcome.OrbitMissed"/>).
    /// </summary>
    public sealed class GravityTurnGuidance : IAscentGuidance
    {
        readonly IUniverseReader _universe;
        readonly IOrbitReader _orbits;
        readonly IVehicleTelemetry _telemetry;
        readonly IBodyFrames _frames;
        readonly IVehicleModuleQuery _modules;
        readonly IStageStack _stages;
        readonly IAscentInsertion _insertion;

        public GravityTurnGuidance(
            IUniverseReader universe,
            IOrbitReader orbits,
            IVehicleTelemetry telemetry,
            IBodyFrames frames,
            IVehicleModuleQuery modules,
            IStageStack stages,
            IAscentInsertion insertion)
        {
            _universe = universe;
            _orbits = orbits;
            _telemetry = telemetry;
            _frames = frames;
            _modules = modules;
            _stages = stages;
            _insertion = insertion;
        }

        public bool IsComplete(IVehicleReader vehicle, AscentParameters parameters) =>
            vehicle.Situation != Situation.Prelaunch
            && vehicle.Throttle <= 0
            && _telemetry.TryGet(vehicle.Id, out VehicleTelemetrySnapshot telemetry) && telemetry.Thrust <= 0
            && _orbits.TryGet(vehicle.Id, out OrbitReadout orbit) && Reached(in orbit, parameters);

        public ControlInput Guide(IVehicleReader vehicle, in ControlInput input, FlightProgramState program, in StepContext context)
        {
            AscentParameters parameters = program.Ascent;
            PoweredGuidanceMemory memory = program.Guidance;
            int last = vehicle.LastStageRequestCount;
            Vector3d nose = vehicle.Attitude.Rotate(Vector3d.UnitZ);
            if (!_orbits.TryGet(vehicle.Id, out OrbitReadout orbit) || !_telemetry.TryGet(vehicle.Id, out VehicleTelemetrySnapshot telemetry))
            {
                return Fly(program, input.Commanded(0.0, nose, last), in memory);
            }

            IReadOnlyList<IPartReader> parts = vehicle.Parts;
            bool canStage = vehicle.CurrentStage < vehicle.StageCount && vehicle.CurrentStage <= vehicle.AscentStageLimit;
            bool lit = _modules.AnyEngineIgnited(parts);
            double dynamicPressure = orbit.Local.Air.DynamicPressure;
            double throttle = BurnThrottle(in telemetry, parameters, _modules.MinimumThrottle(parts), dynamicPressure);

            double time = context.Time;
            Vector3d r = vehicle.Position;
            QuaternionD local = _frames.LocalFrameToInertial(vehicle.ReferenceBody, _frames.ToGeodetic(vehicle.ReferenceBody, r, time), time);
            Vector3d up = local.Rotate(Vector3d.UnitZ);

            if (vehicle.Situation == Situation.Prelaunch)
            {
                bool release = _modules.IsClamped(parts) && (telemetry.ThrustToWeight >= parameters.ReleaseThrustToWeight || telemetry.Thrust >= 0.999 * throttle * telemetry.MaxThrust);
                bool stage = canStage && (!lit || release);
                // The target plane from the site and the inertial azimuth, kept on the program's saved memory: its value at the
                // last step on the pad (lift-off) is the one the burn flies to.
                PoweredGuidanceMemory pad = memory;
                pad.PlaneNormal = _insertion.LaunchPlane(vehicle, parameters, time);
                return Fly(program, input.Commanded(throttle, up, stage ? last + 1 : last), in pad);
            }

            // Cut off: the throttle stays closed through the tail-off, the nose held where the burn left it (a swing to
            // prograde under the spooling-down thrust would bend the stack); stopped short of the target, the program lets go.
            if (memory.Status == PoweredGuidanceStatus.CutOff)
            {
                return telemetry.Thrust > 0 ? Fly(program, input.Commanded(0.0, input.HoldDirection, last), in memory) : LetGo(program, input.Commanded(0.0, input.HoldDirection, last), ProgramOutcome.OrbitMissed);
            }

            bool restartable = _modules.AnyEngineRestartable(parts);
            if (!lit && !restartable && !canStage && !(telemetry.Thrust > 0))
            {
                return LetGo(program, input.Commanded(0.0, nose, last), ProgramOutcome.AscentStagesSpent);
            }

            double altitude = orbit.Local.Altitude;
            bool wantsStage = canStage &&
                              ((!lit && !restartable) ||
                               (lit && altitude >= parameters.JettisonAltitude && dynamicPressure <= parameters.JettisonDynamicPressure
                                && _stages.Next(vehicle.Id).IsPureJettison));
            int request = wantsStage ? last + 1 : last;

            bool pastMaxQ = vehicle.MaxDynamicPressure.DynamicPressure >= parameters.HandoverDynamicPressure && dynamicPressure < parameters.HandoverDynamicPressure;
            if (memory.Status == PoweredGuidanceStatus.Idle && altitude < parameters.HandoverAltitude && !pastMaxQ)
            {
                return Fly(program, input.Commanded(throttle, Limited(nose, GravityTurn(local, in orbit, parameters), parameters.SteeringErrorLimit), request), in memory);
            }

            double thrustAcceleration = telemetry.Mass > 0 ? throttle * telemetry.MaxThrust / telemetry.Mass : 0;
            InsertionStep step = _insertion.Step(vehicle, parameters, in memory, in context, throttle, thrustAcceleration);
            if (step.CutOff)
            {
                // The cut-off inside this step: the engines run up to it (Propulsion), then the throttle stays closed.
                return Fly(program, input.Commanded(throttle, step.Steers ? Limited(nose, step.Direction, parameters.SteeringErrorLimit) : nose, last)
                    .WithShutdownAt(step.ShutdownTime), step.Memory);
            }

            if (step.Verdict != ProgramOutcome.None)
            {
                Vector3d hold = step.Steers ? step.Direction : thrustAcceleration > 0 ? GravityTurn(local, in orbit, parameters) : nose;
                program.Release(step.Verdict, ProgramReport.Of(FlightProgramId.Ascent, step.Shortfall));
                return input.Commanded(throttle, Limited(nose, hold, parameters.SteeringErrorLimit), last);
            }

            // Not converged yet: the gravity turn's prograde while thrusting, the nose where it points in a gap.
            Vector3d direction = step.Steers ? step.Direction : thrustAcceleration > 0 ? GravityTurn(local, in orbit, parameters) : nose;
            return Fly(program, input.Commanded(throttle, Limited(nose, direction, parameters.SteeringErrorLimit), request), step.Memory);
        }

        /// <summary>Keeps <paramref name="memory"/> on the program and flies <paramref name="command"/>.</summary>
        static ControlInput Fly(FlightProgramState program, in ControlInput command, in PoweredGuidanceMemory memory)
        {
            program.Guidance = memory;
            return command;
        }

        /// <summary>The program lets go for <paramref name="outcome"/>, flying <paramref name="command"/> (engines closed) this step.</summary>
        static ControlInput LetGo(FlightProgramState program, in ControlInput command, ProgramOutcome outcome)
        {
            program.Release(outcome);
            return command;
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

        static bool Reached(in OrbitReadout orbit, AscentParameters parameters) =>
            orbit.Orbit.IsClosed && orbit.Orbit.PeriapsisAltitude >= parameters.TargetAltitude - parameters.OrbitTolerance;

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
            double start = parameters.BucketStart * parameters.MaxDynamicPressure;
            double depth = MathD.Clamp01((dynamicPressure - start) / (parameters.MaxDynamicPressure - start));
            double bucket = 1.0 - depth * (1.0 - minimumThrottle);
            return System.Math.Max(System.Math.Min(limited, bucket), minimumThrottle);
        }

        static Vector3d Azimuth(QuaternionD local, double azimuth) =>
            local.Rotate(Vector3d.UnitX) * System.Math.Sin(azimuth) + local.Rotate(Vector3d.UnitY) * System.Math.Cos(azimuth);
    }
}

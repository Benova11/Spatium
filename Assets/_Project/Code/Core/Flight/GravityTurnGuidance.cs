using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// A vacuum gravity-turn ascent with a circularisation burn, as a pure function of the vehicle's state (no memory of
    /// its own). In order:
    /// <list type="number">
    /// <item>Staging: on the pad, or when no ignited engine is left running, request the next stage (if any).</item>
    /// <item>Done: periapsis at or above the target → throttle 0, hold prograde.</item>
    /// <item>Ascent: apoapsis below the target → burn along the pitch program (see <see cref="AscentParameters"/>) on the
    /// launch azimuth.</item>
    /// <item>Circularise: otherwise point along Δv = v_circular(r)·(horizontal prograde) − v and burn while the vehicle is
    /// within half the burn time (|Δv| over the available acceleration) of apoapsis, before or after it, or the orbit is
    /// already nearly circular (e &lt; <see cref="NearlyCircular"/>), or it is descending (past apoapsis and still short
    /// of orbit: never coast back down).</item>
    /// </list>
    /// Throttle while burning is min(1, a_max·m / F_vac) for the running engines — the acceleration limit
    /// <see cref="AscentParameters.MaxAcceleration"/> exactly in vacuum, and conservative under back-pressure. Attitude is
    /// <see cref="AttitudeMode.HoldDirection"/>.
    /// </summary>
    public sealed class GravityTurnGuidance : IAscentGuidance
    {
        /// <summary>Below this eccentricity the apoapsis is ill-defined, so the circularisation burn runs wherever the vehicle is.</summary>
        const double NearlyCircular = 0.005;

        readonly IUniverseReader _universe;
        readonly IOrbitReader _orbits;
        readonly IVehicleTelemetry _telemetry;
        readonly IBodyFrames _frames;
        readonly IBodyCatalog _catalog;

        public GravityTurnGuidance(IUniverseReader universe, IOrbitReader orbits, IVehicleTelemetry telemetry, IBodyFrames frames, IBodyCatalog catalog)
        {
            _universe = universe;
            _orbits = orbits;
            _telemetry = telemetry;
            _frames = frames;
            _catalog = catalog;
        }

        public ControlInput Guide(IVehicleReader vehicle, AscentParameters parameters)
        {
            if (!_orbits.TryGet(vehicle.Id, out OrbitReadout orbit) || !_telemetry.TryGet(vehicle.Id, out VehicleTelemetrySnapshot telemetry))
            {
                return default;
            }

            bool prelaunch = vehicle.Situation == Situation.Prelaunch;
            int stageRequest = vehicle.CurrentStage;
            if ((prelaunch || !HasRunningEngine(vehicle)) && vehicle.CurrentStage < vehicle.StageCount)
            {
                stageRequest++;
            }

            Vector3d r = vehicle.Position;
            Vector3d v = vehicle.Velocity;
            QuaternionD local = _frames.LocalFrameToInertial(vehicle.ReferenceBody, _frames.ToGeodetic(vehicle.ReferenceBody, r, _universe.Time), _universe.Time);
            Vector3d up = local.Rotate(Vector3d.UnitZ);

            if (prelaunch)
            {
                return Input(1.0, up, stageRequest);
            }

            OrbitShape shape = orbit.Orbit;
            if (shape.PeriapsisAltitude >= parameters.TargetPeriapsisAltitude)
            {
                return Input(0.0, v, stageRequest);
            }

            double burnThrottle = telemetry.MaxThrust > 0
                ? MathD.Clamp01(parameters.MaxAcceleration * telemetry.Mass / telemetry.MaxThrust)
                : 1.0;
            if (shape.ApoapsisAltitude < parameters.TargetApoapsisAltitude)
            {
                Vector3d direction = PitchProgram(local, orbit.Local, parameters);
                return Input(burnThrottle, direction, stageRequest);
            }

            Vector3d horizontal = Vector3d.ProjectOnPlane(v, up).Normalized;
            double circularSpeed = System.Math.Sqrt(_catalog.Get(vehicle.ReferenceBody).GravitationalParameter / r.Magnitude);
            Vector3d deltaV = horizontal * circularSpeed - v;
            double acceleration = System.Math.Min(telemetry.MaxThrust / telemetry.Mass, parameters.MaxAcceleration);
            double burnTime = acceleration > 0 ? deltaV.Magnitude / acceleration : double.PositiveInfinity;
            double sinceApoapsis = shape.Period - shape.TimeToApoapsis;
            bool burn = shape.TimeToApoapsis <= 0.5 * burnTime || sinceApoapsis <= 0.5 * burnTime || shape.Eccentricity < NearlyCircular
                        || orbit.Local.VerticalSpeed < 0;
            Vector3d pointing = deltaV.SqrMagnitude > 1e-6 ? deltaV : v;
            return Input(burn ? burnThrottle : 0.0, pointing, stageRequest);
        }

        static Vector3d PitchProgram(QuaternionD local, in LocalFlightReadout flight, AscentParameters parameters)
        {
            Vector3d east = local.Rotate(Vector3d.UnitX);
            Vector3d north = local.Rotate(Vector3d.UnitY);
            Vector3d up = local.Rotate(Vector3d.UnitZ);
            double elevation = 0.5 * System.Math.PI;
            if (flight.SurfaceSpeed >= parameters.PitchOverSpeed)
            {
                double f = MathD.Clamp01(flight.Altitude / parameters.TurnEndAltitude);
                elevation -= (0.5 * System.Math.PI - parameters.FinalPitch) * System.Math.Pow(f, parameters.TurnShape);
            }

            Vector3d horizontal = east * System.Math.Sin(parameters.LaunchAzimuth) + north * System.Math.Cos(parameters.LaunchAzimuth);
            return up * System.Math.Sin(elevation) + horizontal * System.Math.Cos(elevation);
        }

        static bool HasRunningEngine(IVehicleReader vehicle)
        {
            IReadOnlyList<IPartReader> parts = vehicle.Parts;
            for (int i = 0; i < parts.Count; i++)
            {
                IReadOnlyList<IPartModuleReader> modules = parts[i].Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is IEngineModuleReader engine && engine.Ignited)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        static ControlInput Input(double throttle, Vector3d direction, int stageRequest) =>
            new ControlInput(throttle, 0, 0, 0, AttitudeMode.HoldDirection, direction.Normalized, stageRequest);
    }
}

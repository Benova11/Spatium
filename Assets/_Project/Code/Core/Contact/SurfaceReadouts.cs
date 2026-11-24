using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// The reference <see cref="ISurfaceReadouts"/> (formulas: <see cref="SurfaceReadout"/>; brief §D). Thrust, mass flow,
    /// propellant and local gravity are the telemetry's (the running engines at full throttle: with the engine off the stop
    /// and hover figures are +∞); the contact points are the contact geometry's, the ground the terrain's. Allocation-free once
    /// warm.
    /// </summary>
    public sealed class SurfaceReadouts : ISurfaceReadouts
    {
        readonly UniverseState _universe;
        readonly IBodyFrames _frames;
        readonly ITerrainModel _terrain;
        readonly IContactGeometry _geometry;
        readonly IMassProperties _mass;
        readonly IVehicleTelemetry _telemetry;
        readonly IStaticStability _stability;
        ContactCandidate[] _candidates = new ContactCandidate[64];

        public SurfaceReadouts(
            UniverseState universe,
            IBodyFrames frames,
            ITerrainModel terrain,
            IContactGeometry geometry,
            IMassProperties mass,
            IVehicleTelemetry telemetry,
            IStaticStability stability)
        {
            _universe = universe;
            _frames = frames;
            _terrain = terrain;
            _geometry = geometry;
            _mass = mass;
            _telemetry = telemetry;
            _stability = stability;
        }

        public bool TryGet(VehicleId id, double spoolTime, out SurfaceReadout readout)
        {
            readout = default;
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle) || !_telemetry.TryGet(id, out VehicleTelemetrySnapshot telemetry))
            {
                return false;
            }

            BodyId body = vehicle.ReferenceBody;
            double time = _universe.Time;
            MassProperties mass = _mass.Get(vehicle);
            Vector3d r = vehicle.Position;
            Vector3d up = r.Normalized;
            Vector3d velocity = vehicle.Velocity - _frames.RotationVelocityAt(body, r);
            double vertical = Vector3d.Dot(velocity, up);
            Vector3d horizontal = velocity - up * vertical;

            // Radar altitude: the lowest contact point over the ground below it (pads if any are down, else the hull).
            int count = _geometry.Collect(vehicle, time, ref _candidates);
            bool pads = false;
            for (int i = 0; i < count && !pads; i++)
            {
                pads = _candidates[i].Leg != null;
            }

            double radar = double.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                if (pads && _candidates[i].Leg == null)
                {
                    continue;
                }

                Vector3d point = r + vehicle.Attitude.Rotate(_candidates[i].Point - mass.CentreOfMass);
                GeodeticCoordinate where = _frames.ToGeodetic(body, point, time);
                radar = System.Math.Min(radar, where.Altitude - _terrain.HeightAt(body, where));
            }

            Vector3d forward = vehicle.Attitude.Rotate(Vector3d.UnitY), right = vehicle.Attitude.Rotate(Vector3d.UnitX);
            Vector3d forwardLevel = forward - up * Vector3d.Dot(forward, up), rightLevel = right - up * Vector3d.Dot(right, up);
            double forwardSpeed = forwardLevel.SqrMagnitude > 0 ? Vector3d.Dot(horizontal, forwardLevel.Normalized) : 0;
            double lateralSpeed = rightLevel.SqrMagnitude > 0 ? Vector3d.Dot(horizontal, rightLevel.Normalized) : 0;

            double g = telemetry.LocalGravity;
            double h = System.Math.Max(0.0, radar);
            double timeToImpact = g > 0 ? (vertical + System.Math.Sqrt(vertical * vertical + 2.0 * g * h)) / g : double.PositiveInfinity;

            double descent = -vertical;
            double stopHeight, ignition;
            double cosine = Vector3d.Dot(vehicle.Attitude.Rotate(Vector3d.UnitZ), up);
            var burn = new StopBurn(telemetry.MaxThrust * cosine, telemetry.MaxMassFlow, telemetry.Mass, g, spoolTime);
            // STOP in any regime (UX return-and-entry §16): full thrust from now, braking down the velocity's line, integrated forward to the
            // stop or the ground below.
            StopTrajectory stop = StopTrajectory.Integrate(vertical, horizontal.Magnitude, telemetry.MaxThrust, telemetry.MaxMassFlow, telemetry.Mass, g, spoolTime,
                r.Magnitude, telemetry.BurnTimeRemaining, h);
            // Signed (UX gate S6 re-run N3): a stop down a climbing velocity line ends higher than now, and STOP reads above RDR — the floor at
            // zero made STOP equal RDR at the start of braking (VS +1.4 m/s at PDI: the line climbs ~0.4 km over its ~470 km).
            stopHeight = stop.CanStop ? stop.HeightLost : double.PositiveInfinity;
            if (horizontal.Magnitude > System.Math.Abs(vertical))
            {
                // Braking, mostly horizontal: the coast-then-stop ignition is a vertical question (the HUD shows it with the engine off only).
                ignition = double.NaN;
            }
            else
            {
                ignition = burn.CanStop ? burn.LatestIgnition(descent, h) : double.PositiveInfinity;
            }

            double stopLatitude = double.NaN, stopLongitude = double.NaN;
            if (stop.CanStop)
            {
                // The stop point: the ground below where the stop ends, along the surface heading.
                Vector3d along = horizontal.SqrMagnitude > 0 ? horizontal.Normalized : Vector3d.Zero;
                // Along the surface: the downrange as an arc at the vehicle's radius.
                double arc = stop.Downrange / r.Magnitude;
                Vector3d over = (up * System.Math.Cos(arc) + along * System.Math.Sin(arc)) * r.Magnitude;
                GeodeticCoordinate end = _frames.ToGeodetic(body, over, time);
                stopLatitude = end.Latitude;
                stopLongitude = end.Longitude;
            }

            double hoverThrottle = telemetry.MaxThrust > 0 ? telemetry.Mass * g / telemetry.MaxThrust : double.PositiveInfinity;
            double propellant = telemetry.BurnTimeRemaining * telemetry.MaxMassFlow;
            double exhaust = telemetry.MaxMassFlow > 0 ? telemetry.MaxThrust / telemetry.MaxMassFlow : 0;
            double hoverTime = g > 0 && propellant > 0 && propellant < telemetry.Mass
                ? exhaust / g * System.Math.Log(telemetry.Mass / (telemetry.Mass - propellant))
                : 0.0;

            double margin = double.NaN, tipAngle = double.NaN;
            Vector3d gravity = vehicle.Forces.GravityAcceleration;
            Vector3d upAlongGravity = vehicle.Attitude.Inverse.Rotate((gravity.SqrMagnitude > 0 ? -gravity : r).Normalized);
            if (_stability.TryEvaluate(vehicle, upAlongGravity, time, out double m, out double height))
            {
                margin = m;
                tipAngle = System.Math.Atan2(m, height);
            }

            // The fall TimeToImpact propagates (uniform g, horizontal speed kept), carried to the ground: energy conserved.
            double horizontalSpeed = horizontal.Magnitude;
            double impactSpeed = g > 0 ? System.Math.Sqrt(vertical * vertical + 2.0 * g * h + horizontalSpeed * horizontalSpeed) : double.NaN;
            double tilt = Vector3d.Angle(vehicle.Attitude.Rotate(Vector3d.UnitZ), up);
            double rigidTipLimit = _stability.RigidTipLimit(vehicle, time);
            rigidTipLimit = double.IsPositiveInfinity(rigidTipLimit) ? double.NaN : rigidTipLimit;
            Vector3d heading = horizontalSpeed > SurfaceReadout.HeadingSpeedFloor ? horizontal / horizontalSpeed : Vector3d.Zero;

            readout = new SurfaceReadout(radar, vertical, horizontalSpeed, forwardSpeed, lateralSpeed, timeToImpact, stopHeight, ignition,
                hoverThrottle, hoverTime, margin, tipAngle, impactSpeed, tilt, rigidTipLimit, heading,
                stop.CanStop ? stop.Downrange : double.NaN, stopLatitude, stopLongitude,
                stop.CanStop ? telemetry.StageDeltaV - stop.DeltaV : double.NegativeInfinity, stop.GroundTime, stop.GroundSpeed);
            return true;
        }
    }
}

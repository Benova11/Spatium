using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IDescentSiteGeometry"/>: the site from the memory's latitude and longitude at the terrain's height,
    /// the gates uprange of it along the frozen approach direction (<see cref="DescentMemory.Downrange"/>), the body's rotation from
    /// its frames.
    /// </summary>
    public sealed class DescentSiteGeometry : IDescentSiteGeometry
    {
        /// <summary>
        /// A numerical guard: the closing speeds in APPROACH's arrival estimate are taken at least this, m/s, so a vehicle that has
        /// stopped closing gets a long (finite) arrival time rather than a division by zero.
        /// </summary>
        const double ClosingSpeedFloor = 1e-3;

        /// <summary>A numerical guard: a site closer than this (horizontally) to the point below the vehicle has no direction from it, m.</summary>
        const double ColocatedDistance = 1.0;

        readonly DescentEnvironment _world;
        readonly DescentSettings _settings;

        public DescentSiteGeometry(DescentEnvironment world, DescentSettings settings)
        {
            _world = world;
            _settings = settings;
        }

        public Vector3d SitePosition(in DescentMemory memory, double time)
        {
            double height = _world.Terrain.HeightAt(memory.Body, new GeodeticCoordinate(memory.SiteLatitude, memory.SiteLongitude, 0.0));
            return _world.Frames.SurfacePosition(memory.Body, new GeodeticCoordinate(memory.SiteLatitude, memory.SiteLongitude, height), time);
        }

        public void GateState(in DescentMemory memory, DescentGate gate, double time, out Vector3d position, out Vector3d velocity)
        {
            Vector3d site = SitePosition(in memory, time);
            Vector3d up = site.Normalized;
            Vector3d downrange = _world.Frames.BodyFixedToInertial(memory.Body, time).Rotate(memory.Downrange);
            position = site + up * gate.Height - downrange * gate.Uprange;
            velocity = downrange * gate.HorizontalSpeed + up * gate.VerticalSpeed + _world.Frames.RotationVelocityAt(memory.Body, position);
        }

        public BrakingGate HighGate(in DescentMemory memory, double arrival)
        {
            GateState(in memory, _settings.HighGate, arrival, out Vector3d position, out Vector3d velocity);
            return new BrakingGate(position, velocity, _world.Frames.BodyFixedToInertial(memory.Body, arrival).Rotate(memory.Downrange));
        }

        public Vector3d ApproachDirection(StateVector state, in DescentMemory memory, double time)
        {
            Vector3d up = SitePosition(in memory, time).Normalized;
            Vector3d track = Vector3d.Cross(Vector3d.Cross(state.Position, state.Velocity), up);
            Vector3d level = (track - up * Vector3d.Dot(track, up)).Normalized;
            return _world.Frames.BodyFixedToInertial(memory.Body, time).Inverse.Rotate(level);
        }

        public Vector3d EntryDirection(IVehicleReader vehicle, in DescentMemory memory, double time)
        {
            Vector3d site = SitePosition(in memory, time);
            Vector3d up = site.Normalized;
            Vector3d toSite = site - vehicle.Position;
            Vector3d level = toSite - up * Vector3d.Dot(toSite, up);
            if (!(level.Magnitude > ColocatedDistance))
            {
                Vector3d surface = SurfaceVelocity(vehicle, out _);
                level = surface - up * Vector3d.Dot(surface, up);
            }

            if (!(level.Magnitude > ColocatedDistance * 1e-3))
            {
                // Still over the site: any level direction does (the gates then lie uprange along it).
                level = Vector3d.Cross(Vector3d.UnitZ, up);
                level = level.SqrMagnitude > 0 ? level : Vector3d.UnitX;
            }

            return _world.Frames.BodyFixedToInertial(memory.Body, time).Inverse.Rotate(level.Normalized);
        }

        /// <summary>
        /// The shorter of the constant-deceleration estimates on the horizontal (2·R_h/(v_h + v_h,gate)) and the vertical
        /// (2·Δh/(|v_z| + |v_z,gate|)) — the descent, not the range, sets a short approach, and every second hovering costs g·1 s of
        /// Δv (measured: the horizontal estimate alone gave 154 s against 121 s).
        /// </summary>
        public double ApproachTimeToGo(StateVector state, in DescentMemory memory, double now)
        {
            DescentGate gate = _settings.LowGate;
            GateState(in memory, gate, now, out Vector3d position, out _);
            Vector3d up = state.Position.Normalized;
            Vector3d surface = state.Velocity - _world.Frames.RotationVelocityAt(memory.Body, state.Position);
            double vertical = Vector3d.Dot(surface, up);
            double horizontal = (surface - up * vertical).Magnitude;
            Vector3d offset = position - state.Position;
            double drop = -Vector3d.Dot(offset, up);
            double range = (offset + up * drop).Magnitude;
            double byRange = 2.0 * range / System.Math.Max(ClosingSpeedFloor, horizontal + gate.HorizontalSpeed);
            double byHeight = drop > 0 ? 2.0 * drop / System.Math.Max(ClosingSpeedFloor, -vertical - gate.VerticalSpeed) : byRange;
            return System.Math.Max(_settings.MinimumTimeToGo, System.Math.Min(byRange, byHeight));
        }

        public double SiteRange(IVehicleReader vehicle, in DescentMemory memory, double time) =>
            memory.Phase == ProgramPhase.None ? double.NaN : (SitePosition(in memory, time) - vehicle.Position).Magnitude;

        public double SiteDistance(IVehicleReader vehicle, in DescentMemory memory, double time)
        {
            Vector3d site = SitePosition(in memory, time);
            Vector3d below = vehicle.Position.Normalized * site.Magnitude;
            return (below - site).Magnitude;
        }

        public Vector3d SurfaceVelocity(IVehicleReader vehicle, out Vector3d up)
        {
            up = vehicle.Position.Normalized;
            return vehicle.Velocity - _world.Frames.RotationVelocityAt(vehicle.ReferenceBody, vehicle.Position);
        }
    }
}

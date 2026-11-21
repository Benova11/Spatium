using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// APPROACH (brief §D; Apollo P64's quadratic approach): <see cref="ZemZev"/> in its free-fall form (the coast from the gravity
    /// model) to the low gate on a fixed arrival time — t_go from <see cref="IDescentSiteGeometry.ApproachTimeToGo"/> on entry, then
    /// counting down, never under <see cref="DescentSettings.MinimumTimeToGo"/> — with the thrust's tilt held under the gate's
    /// limit; done at t_go ≤ <see cref="DescentSettings.GateArrivalTime"/> or at the low gate's radar altitude. Redesignation
    /// (<see cref="IDescentCommands"/>) moves the site within the reachable footprint.
    /// </summary>
    public sealed class DescentApproachPhase : IDescentPhase
    {
        readonly DescentEnvironment _world;
        readonly IDescentSiteGeometry _geometry;
        readonly IDescentThrust _thrust;
        readonly DescentSettings _settings;

        public DescentApproachPhase(DescentEnvironment world, IDescentSiteGeometry geometry, IDescentThrust thrust, DescentSettings settings)
        {
            _world = world;
            _geometry = geometry;
            _thrust = thrust;
            _settings = settings;
        }

        public ProgramPhase Phase => ProgramPhase.DescentApproach;

        /// <summary>The arrival time at the low gate from the state now; the site now is the footprint's centre.</summary>
        public void Enter(in DescentStep step, ref DescentMemory memory)
        {
            memory.TimeToGo = _geometry.ApproachTimeToGo(step.Vehicle.State, in memory, step.Now);
            memory.ApproachSiteLatitude = memory.SiteLatitude;
            memory.ApproachSiteLongitude = memory.SiteLongitude;
        }

        public bool Step(in DescentStep step, ref DescentMemory memory, out ControlInput command)
        {
            IVehicleReader vehicle = step.Vehicle;
            double now = step.Now;
            DescentGate gate = _settings.LowGate;
            double timeToGo = System.Math.Max(_settings.MinimumTimeToGo, memory.TimeToGo - step.Context.DeltaTime);
            memory.TimeToGo = timeToGo;
            Vector3d acceleration = ThrustTilt.Limited(Law(vehicle.ReferenceBody, vehicle.State, in memory, gate, now, timeToGo), vehicle.Position.Normalized,
                gate.MaxTilt);
            _world.Surface.TryGet(vehicle.Id, 0.0, out SurfaceReadout surface);
            command = step.Input.Commanded(_thrust.Throttle(vehicle, acceleration.Magnitude * vehicle.Mass, step.MaxThrust), AttitudeMode.HoldDirection, acceleration)
                .WithGear(GearCommand.Deploy);
            return timeToGo <= _settings.GateArrivalTime || surface.RadarAltitude <= gate.Height;
        }

        public ProgramStatus Status(IVehicleReader vehicle, in DescentMemory memory, double now) =>
            DescentStatus.SiteAhead(vehicle, in memory, now, _geometry, _world.Surface);

        /// <summary>
        /// The ZEM/ZEV thrust acceleration to <paramref name="gate"/> at now + t_go, recomputed every step (brief §D), with the free
        /// fall from the gravity model's own coast (<see cref="ZemZev.FromFreeFall"/>: the arc is too long for a constant g).
        /// </summary>
        Vector3d Law(BodyId body, StateVector state, in DescentMemory memory, DescentGate gate, double now, double timeToGo)
        {
            _geometry.GateState(in memory, gate, now + timeToGo, out Vector3d position, out Vector3d velocity);
            StateVector fall = _world.Gravity.Coast(body, state, now, timeToGo);
            return ZemZev.FromFreeFall(position, velocity, fall.Position, fall.Velocity, timeToGo);
        }
    }
}

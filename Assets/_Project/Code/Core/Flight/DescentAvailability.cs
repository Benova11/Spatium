using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IDescentAvailability"/>, in the UX's order (§6.2): flying; attitude control; an airless reference
    /// body; the site (when set) on it — entering APPROACH, inside the approach envelope and with the horizontal speed stoppable short of
    /// it; periapsis below the engage altitude or the vehicle already below the engage altitude;
    /// legs; an engine; local T/W at full throttle; the minimum throttle under hover; Δv for the free-fall surface speed at the
    /// datum plus the margin.
    /// </summary>
    public sealed class DescentAvailability : IDescentAvailability
    {
        readonly IFlightPlanReader _plans;
        readonly DescentEnvironment _world;
        readonly ProgramVehicleServices _vehicles;
        readonly IDescentThrust _thrust;
        readonly IDescentSiteGeometry _geometry;
        readonly IDescentEngagement _engagement;
        readonly DescentSettings _settings;

        public DescentAvailability(IFlightPlanReader plans, DescentEnvironment world, ProgramVehicleServices vehicles, IDescentThrust thrust,
            IDescentSiteGeometry geometry, IDescentEngagement engagement, DescentSettings settings)
        {
            _engagement = engagement;
            _geometry = geometry;
            _plans = plans;
            _world = world;
            _vehicles = vehicles;
            _thrust = thrust;
            _settings = settings;
        }

        public ProgramRefusal Check(IVehicleReader vehicle, double now)
        {
            if (vehicle.Situation != Situation.Flying && vehicle.Situation != Situation.Coasting)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NotFlying);
            }

            if (!_vehicles.Authority.HasAuthority(vehicle.Id))
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NoAttitudeControl);
            }

            BodyId body = vehicle.ReferenceBody;
            CelestialBodyDefinition definition = _world.Bodies.Get(body);
            if (definition.Atmosphere.HasAtmosphere)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NotAirless, double.NaN, double.NaN, body);
            }

            PlanTarget target = _plans.TargetOf(vehicle.Id);
            if (target.IsSite && target.Body != body)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.SiteOnAnotherBody, double.NaN, double.NaN, target.Body);
            }

            double mu = definition.GravitationalParameter;
            double radius = definition.Radius;
            double periapsis = _world.PeriapsisRadius(vehicle) - radius;
            double altitude = vehicle.Position.Magnitude - radius;
            if (periapsis > _settings.EngagePeriapsisAltitude && altitude > _settings.EngageAltitude)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.PeriapsisTooHigh, periapsis, _settings.EngagePeriapsisAltitude, body);
            }

            if (target.IsSite && _engagement.EntryPhase(vehicle) == ProgramPhase.DescentApproach)
            {
                // Entering APPROACH (re-engaging below the high gate): only with the site inside the approach envelope. TERMINAL flies
                // down from where it is and does not steer for the site.
                var site = new DescentMemory { Phase = ProgramPhase.DescentApproach, Body = body, SiteLatitude = target.Latitude, SiteLongitude = target.Longitude };
                double distance = _geometry.SiteDistance(vehicle, in site, now);
                if (distance > _settings.HighGate.Uprange)
                {
                    return ProgramRefusal.Of(ProgramRefusalKind.SiteOutOfReach, distance, _settings.HighGate.Uprange, body);
                }

                // … and only when the horizontal speed can be killed short of it (S4 review, routed to S5 T4): stopping at the approach's
                // tilt limit takes v_h²/(2·g·tan θ_max), which must not exceed the distance to the site plus the high gate's uprange.
                double stopping = _engagement.StoppingDistance(vehicle, now);
                if (stopping > distance + _settings.HighGate.Uprange)
                {
                    return ProgramRefusal.Of(ProgramRefusalKind.SiteOutOfReach, stopping, distance + _settings.HighGate.Uprange, body);
                }
            }

            if (!HasLegs(vehicle))
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NoLegs);
            }

            if (!_thrust.TryGetStage(vehicle.Id, out StageSummary stage))
            {
                return ProgramRefusal.Of(ProgramRefusalKind.NoEngine);
            }

            double mass = vehicle.Mass;
            double gravity = mu / vehicle.Position.SqrMagnitude;
            double thrustToWeight = stage.Thrust / (mass * gravity);
            if (thrustToWeight < _settings.MinimumThrustToWeight)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.ThrustToWeightLow, thrustToWeight, _settings.MinimumThrustToWeight, body);
            }

            double minimum = _vehicles.Modules.MinimumThrottle(vehicle.Parts);
            double hover = 1.0 / thrustToWeight;
            if (minimum > hover)
            {
                return ProgramRefusal.Of(ProgramRefusalKind.MinimumThrottleAboveHover, minimum, hover, body);
            }

            double needed = GroundSpeed(vehicle.State, mu, radius, body) * (1.0 + _settings.DeltaVMargin);
            return stage.DeltaV < needed ? ProgramRefusal.Of(ProgramRefusalKind.DeltaVShort, needed, stage.DeltaV, body) : ProgramRefusal.None;
        }

        bool HasLegs(IVehicleReader vehicle)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (_world.Gear.TryGetLeg(vehicle.Parts[i], out _, out _))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The speed to kill to land: the surface-relative speed the vehicle would have at the datum in free fall,
        /// √(v_s² + 2μ(1/R − 1/r)) (vis-viva from here to the reference radius) — the ideal braking Δv, from orbit or from a hover.
        /// </summary>
        double GroundSpeed(StateVector state, double mu, double radius, BodyId body)
        {
            Vector3d surface = state.Velocity - _world.Frames.RotationVelocityAt(body, state.Position);
            return System.Math.Sqrt(System.Math.Max(0.0, surface.SqrMagnitude + 2.0 * mu * (1.0 / radius - 1.0 / state.Position.Magnitude)));
        }
    }
}

using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IDescentEngagement"/>.
    /// <list type="bullet">
    /// <item><b>Entry phase</b>, from the state (S4 T11: re-engaging after a take-over must not restart at ARMED): radar altitude under
    /// the low gate's height → TERMINAL; under the high gate's → APPROACH (the engage check, <see cref="IDescentAvailability"/>, has
    /// already refused a site outside the approach envelope); otherwise ARMED.</item>
    /// <item><b>Site</b>: the vehicle's target when it is a site on its reference body (<see cref="PlanTarget.ForSite"/>); else, from
    /// orbit, a point on the current ground track (<see cref="IPdiPredictor.SiteOnTrack"/>, UX §7.4), and below the high gate the
    /// point where the horizontal velocity is killed at the approach's tilt limit: v_h²/(2·g·tan θ_max) ahead of the point below.</item>
    /// <item><b>Approach direction</b>: from ARMED the ground track's at the site; entering lower, from the point below the vehicle
    /// toward the site (<see cref="IDescentSiteGeometry.EntryDirection"/>).</item>
    /// </list>
    /// </summary>
    public sealed class DescentEngagement : IDescentEngagement
    {
        readonly IFlightPlanReader _plans;
        readonly IDescentSiteGeometry _geometry;
        readonly IPdiPredictor _pdi;
        readonly DescentEnvironment _world;
        readonly DescentSettings _settings;

        public DescentEngagement(IFlightPlanReader plans, IDescentSiteGeometry geometry, IPdiPredictor pdi, DescentEnvironment world, DescentSettings settings)
        {
            _plans = plans;
            _geometry = geometry;
            _pdi = pdi;
            _world = world;
            _settings = settings;
        }

        public DescentMemory Start(IVehicleReader vehicle, double now)
        {
            ProgramPhase entry = EntryPhase(vehicle);
            var memory = new DescentMemory
            {
                Phase = entry,
                Body = vehicle.ReferenceBody,
                SaturatedSince = double.NaN,
                PdiTime = double.NaN,
                PdiCheckedAt = double.NegativeInfinity,
                ContactTime = double.NaN,
                SensedAtPdi = vehicle.SensedDeltaV,
                SensedLast = vehicle.SensedDeltaV,
            };

            PlanTarget target = _plans.TargetOf(vehicle.Id);
            GeodeticCoordinate site = target.IsSite && target.Body == vehicle.ReferenceBody
                ? new GeodeticCoordinate(target.Latitude, target.Longitude, 0.0)
                : entry == ProgramPhase.DescentArmed ? _pdi.SiteOnTrack(vehicle, now) : StoppingPoint(vehicle, now);
            memory.SiteLatitude = site.Latitude;
            memory.SiteLongitude = site.Longitude;
            memory.Downrange = entry == ProgramPhase.DescentArmed
                ? _geometry.ApproachDirection(vehicle.State, in memory, now)
                : _geometry.EntryDirection(vehicle, in memory, now);
            return memory;
        }

        public void FollowTarget(VehicleId vehicle, ref DescentMemory memory)
        {
            PlanTarget target = _plans.TargetOf(vehicle);
            if (target.IsSite && target.Body == memory.Body)
            {
                memory.SiteLatitude = target.Latitude;
                memory.SiteLongitude = target.Longitude;
            }
        }

        public ProgramPhase EntryPhase(IVehicleReader vehicle)
        {
            if (!_world.Surface.TryGet(vehicle.Id, 0.0, out SurfaceReadout surface))
            {
                return ProgramPhase.DescentArmed;
            }

            return surface.RadarAltitude < _settings.LowGate.Height ? ProgramPhase.DescentTerminal
                : surface.RadarAltitude < _settings.HighGate.Height ? ProgramPhase.DescentApproach
                : ProgramPhase.DescentArmed;
        }

        public double StoppingDistance(IVehicleReader vehicle, double now)
        {
            Vector3d velocity = _geometry.SurfaceVelocity(vehicle, out Vector3d up);
            Vector3d horizontal = velocity - up * Vector3d.Dot(velocity, up);
            double gravity = _world.Gravity.AccelerationAt(vehicle.ReferenceBody, vehicle.Position, now).Magnitude;
            return horizontal.SqrMagnitude / (2.0 * gravity * System.Math.Tan(_settings.LowGate.MaxTilt));
        }

        /// <summary>The point v_h²/(2·g·tan θ_max) ahead of the one below the vehicle along its horizontal surface velocity.</summary>
        GeodeticCoordinate StoppingPoint(IVehicleReader vehicle, double now)
        {
            Vector3d velocity = _geometry.SurfaceVelocity(vehicle, out Vector3d up);
            Vector3d horizontal = velocity - up * Vector3d.Dot(velocity, up);
            double reach = StoppingDistance(vehicle, now);
            Vector3d point = vehicle.Position + (horizontal.SqrMagnitude > 0 ? horizontal.Normalized * reach : Vector3d.Zero);
            GeodeticCoordinate where = _world.Frames.ToGeodetic(vehicle.ReferenceBody, point, now);
            return new GeodeticCoordinate(where.Latitude, where.Longitude, 0.0);
        }
    }
}

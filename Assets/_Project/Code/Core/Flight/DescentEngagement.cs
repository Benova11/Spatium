using Spatium.Core.Bodies;
using Spatium.Core.Planning;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IDescentEngagement"/>. The site is the vehicle's target when it is a site on its reference body
    /// (<see cref="PlanTarget.ForSite"/>), else a point on the current ground track (<see cref="IPdiPredictor.SiteOnTrack"/>, UX §7.4);
    /// the approach direction is the ground track's at the site.
    /// </summary>
    public sealed class DescentEngagement : IDescentEngagement
    {
        readonly IFlightPlanReader _plans;
        readonly IDescentSiteGeometry _geometry;
        readonly IPdiPredictor _pdi;

        public DescentEngagement(IFlightPlanReader plans, IDescentSiteGeometry geometry, IPdiPredictor pdi)
        {
            _plans = plans;
            _geometry = geometry;
            _pdi = pdi;
        }

        public DescentMemory Start(IVehicleReader vehicle, double now)
        {
            var memory = new DescentMemory
            {
                Phase = ProgramPhase.DescentArmed,
                Body = vehicle.ReferenceBody,
                SaturatedSince = double.NaN,
                PdiTime = double.NaN,
                PdiCheckedAt = double.NegativeInfinity,
                ContactTime = double.NaN,
                SensedAtPdi = vehicle.SensedDeltaV,
                SensedLast = vehicle.SensedDeltaV,
            };

            PlanTarget target = _plans.TargetOf(vehicle.Id);
            if (target.IsSite && target.Body == vehicle.ReferenceBody)
            {
                memory.SiteLatitude = target.Latitude;
                memory.SiteLongitude = target.Longitude;
            }
            else
            {
                GeodeticCoordinate onTrack = _pdi.SiteOnTrack(vehicle, now);
                memory.SiteLatitude = onTrack.Latitude;
                memory.SiteLongitude = onTrack.Longitude;
            }

            memory.Downrange = _geometry.ApproachDirection(vehicle.State, in memory, now);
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
    }
}

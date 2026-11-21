using Spatium.Core.Contact;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IDescentCommands"/>: the footprint from the program's memory (phase, t_go), the radar altitude and
    /// the thrust left; a move is made in the site frame (downrange = the approach direction the program froze, left = up ×
    /// downrange) on the sphere through the site (the body's radius plus the site's height), measured from the site where APPROACH
    /// began (<see cref="DescentMemory.ApproachSiteLatitude"/>: the footprint's centre, so moves add up), and written through
    /// <see cref="IDescentSiteWriter"/> — the one path that may move a site DESCENT is flying.
    /// </summary>
    public sealed class DescentCommands : IDescentCommands
    {
        readonly IUniverseReader _universe;
        readonly IDescentSiteWriter _sites;
        readonly IFlightPlanReader _plans;
        readonly ISurfaceReadouts _surface;
        readonly IVehicleTelemetry _telemetry;
        readonly IDescentSiteGeometry _geometry;
        readonly DescentSettings _settings;

        public DescentCommands(IUniverseReader universe, IDescentSiteWriter sites, IFlightPlanReader plans, ISurfaceReadouts surface,
            IVehicleTelemetry telemetry, IDescentSiteGeometry geometry, DescentSettings settings)
        {
            _plans = plans;
            _universe = universe;
            _sites = sites;
            _surface = surface;
            _telemetry = telemetry;
            _geometry = geometry;
            _settings = settings;
        }

        public double ReachableRange(VehicleId vehicle)
        {
            if (!_universe.TryGetVehicle(vehicle, out IVehicleReader reader) || reader.Program.Active != FlightProgramId.Descent
                || reader.Program.Descent.Phase != ProgramPhase.DescentApproach
                || !_surface.TryGet(vehicle, 0.0, out SurfaceReadout surface) || surface.RadarAltitude < _settings.RedesignationFloor
                || !_telemetry.TryGet(vehicle, out VehicleTelemetrySnapshot telemetry) || !(telemetry.Mass > 0))
            {
                return 0.0;
            }

            double spare = (1.0 - reader.Throttle) * telemetry.MaxThrust / telemetry.Mass;
            double t = reader.Program.Descent.TimeToGo;
            return System.Math.Min(_settings.RedesignationRange, System.Math.Max(0.0, spare * t * t / 6.0));
        }

        public RedesignationResult Redesignate(VehicleId vehicle, double downrange, double crossrange)
        {
            double step = System.Math.Sqrt(downrange * downrange + crossrange * crossrange);
            if (!_universe.TryGetVehicle(vehicle, out IVehicleReader reader) || reader.Program.Active != FlightProgramId.Descent
                || reader.Program.Descent.Phase != ProgramPhase.DescentApproach)
            {
                return new RedesignationResult(RedesignationOutcome.NotInApproach, step, 0.0);
            }

            _surface.TryGet(vehicle, 0.0, out SurfaceReadout surface);
            if (surface.RadarAltitude < _settings.RedesignationFloor)
            {
                return new RedesignationResult(RedesignationOutcome.BelowFloor, step, 0.0);
            }

            // From the site as it stands: the target (a move earlier in this frame is not in the memory until the next step).
            DescentMemory memory = reader.Program.Descent;
            PlanTarget target = _plans.TargetOf(vehicle);
            if (target.IsSite && target.Body == memory.Body)
            {
                memory.SiteLatitude = target.Latitude;
                memory.SiteLongitude = target.Longitude;
            }

            double radius = _geometry.SitePosition(in memory, _universe.Time).Magnitude;
            Vector3d up = Unit(memory.SiteLatitude, memory.SiteLongitude);
            Vector3d left = Vector3d.Cross(up, memory.Downrange);
            Vector3d moved = (up * radius + memory.Downrange * downrange + left * crossrange).Normalized;
            double offset = radius * Vector3d.Angle(moved, Unit(memory.ApproachSiteLatitude, memory.ApproachSiteLongitude));
            double reach = ReachableRange(vehicle);
            if (offset > reach)
            {
                return new RedesignationResult(RedesignationOutcome.BeyondReach, offset, reach);
            }

            _sites.MoveSite(vehicle, PlanTarget.ForSite(memory.Body, System.Math.Asin(MathD.Clamp(moved.Z, -1, 1)), System.Math.Atan2(moved.Y, moved.X)));
            return new RedesignationResult(RedesignationOutcome.Moved, offset, reach);
        }

        /// <summary>The body-fixed unit vector at (<paramref name="latitude"/>, <paramref name="longitude"/>).</summary>
        static Vector3d Unit(double latitude, double longitude) =>
            new Vector3d(System.Math.Cos(latitude) * System.Math.Cos(longitude), System.Math.Cos(latitude) * System.Math.Sin(longitude), System.Math.Sin(latitude));
    }
}

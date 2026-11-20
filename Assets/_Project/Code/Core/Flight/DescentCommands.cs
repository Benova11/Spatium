using Spatium.Core.Bodies;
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
    /// downrange) on the sphere through the site, and written as the vehicle's new site target.
    /// </summary>
    public sealed class DescentCommands : IDescentCommands
    {
        readonly IUniverseReader _universe;
        readonly ITargetEditor _targets;
        readonly ISurfaceReadouts _surface;
        readonly IVehicleTelemetry _telemetry;
        readonly DescentSettings _settings;

        public DescentCommands(IUniverseReader universe, ITargetEditor targets, ISurfaceReadouts surface,
            IVehicleTelemetry telemetry, DescentSettings settings)
        {
            _universe = universe;
            _targets = targets;
            _surface = surface;
            _telemetry = telemetry;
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
            double requested = System.Math.Sqrt(downrange * downrange + crossrange * crossrange);
            if (!_universe.TryGetVehicle(vehicle, out IVehicleReader reader) || reader.Program.Active != FlightProgramId.Descent
                || reader.Program.Descent.Phase != ProgramPhase.DescentApproach)
            {
                return new RedesignationResult(RedesignationOutcome.NotInApproach, requested, 0.0);
            }

            _surface.TryGet(vehicle, 0.0, out SurfaceReadout surface);
            if (surface.RadarAltitude < _settings.RedesignationFloor)
            {
                return new RedesignationResult(RedesignationOutcome.BelowFloor, requested, 0.0);
            }

            double reach = ReachableRange(vehicle);
            if (requested > reach)
            {
                return new RedesignationResult(RedesignationOutcome.BeyondReach, requested, reach);
            }

            DescentMemory memory = reader.Program.Descent;
            Vector3d up = new Vector3d(System.Math.Cos(memory.SiteLatitude) * System.Math.Cos(memory.SiteLongitude),
                System.Math.Cos(memory.SiteLatitude) * System.Math.Sin(memory.SiteLongitude), System.Math.Sin(memory.SiteLatitude));
            Vector3d left = Vector3d.Cross(up, memory.Downrange);
            double radius = reader.Position.Magnitude;
            Vector3d moved = (up * radius + memory.Downrange * downrange + left * crossrange).Normalized;
            _targets.SetTarget(vehicle, PlanTarget.ForSite(memory.Body, System.Math.Asin(MathD.Clamp(moved.Z, -1, 1)), System.Math.Atan2(moved.Y, moved.X)));
            return new RedesignationResult(RedesignationOutcome.Moved, requested, reach);
        }
    }
}

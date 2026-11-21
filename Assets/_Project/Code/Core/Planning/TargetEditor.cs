using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The reference <see cref="ITargetEditor"/> and <see cref="IDescentSiteWriter"/>: writes <c>VehicleState.Target</c> after checking the
    /// body exists (and, for a site, that the latitude is within ±90° and both angles are finite; the longitude is wrapped to (−π, π]).
    /// While DESCENT is engaged past ARMED a site edit through <see cref="ITargetEditor"/> is refused
    /// (<see cref="TargetEditRefusal.SiteFlownByDescent"/>): the site then moves only by redesignation, through <see cref="IDescentSiteWriter"/>.
    /// </summary>
    public sealed class TargetEditor : ITargetEditor, IDescentSiteWriter
    {
        readonly UniverseState _universe;
        readonly IBodyCatalog _catalog;

        public TargetEditor(UniverseState universe, IBodyCatalog catalog)
        {
            _universe = universe;
            _catalog = catalog;
        }

        public bool SetTarget(VehicleId vehicle, PlanTarget target) =>
            Check(vehicle, target) == TargetEditRefusal.None && Write(vehicle, target);

        public bool ClearTarget(VehicleId vehicle) => SetTarget(vehicle, PlanTarget.None);

        public TargetEditRefusal Check(VehicleId vehicle, PlanTarget target)
        {
            if (!_universe.TryGetVehicle(vehicle, out VehicleState state))
            {
                return TargetEditRefusal.UnknownVehicle;
            }

            TargetEditRefusal valid = Validate(target);
            if (valid != TargetEditRefusal.None)
            {
                return valid;
            }

            FlightProgramState program = state.Program;
            bool descending = program.Active == FlightProgramId.Descent && program.Descent.Phase != ProgramPhase.None
                                                                        && program.Descent.Phase != ProgramPhase.DescentArmed;
            return target.Kind == TargetKind.Site && descending ? TargetEditRefusal.SiteFlownByDescent : TargetEditRefusal.None;
        }

        public bool MoveSite(VehicleId vehicle, PlanTarget site) =>
            site.Kind == TargetKind.Site && _universe.TryGetVehicle(vehicle, out _) && Validate(site) == TargetEditRefusal.None && Write(vehicle, site);

        TargetEditRefusal Validate(PlanTarget target)
        {
            if ((target.Kind == TargetKind.Body || target.Kind == TargetKind.Site) && !_catalog.Contains(target.Body))
            {
                return TargetEditRefusal.UnknownBody;
            }

            return target.Kind == TargetKind.Site
                   && (!(System.Math.Abs(target.Latitude) <= 0.5 * System.Math.PI) || double.IsNaN(target.Longitude) || double.IsInfinity(target.Longitude))
                ? TargetEditRefusal.InvalidSite
                : TargetEditRefusal.None;
        }

        bool Write(VehicleId vehicle, PlanTarget target)
        {
            _universe.TryGetVehicle(vehicle, out VehicleState state);
            if (target.Kind == TargetKind.Site)
            {
                target = PlanTarget.ForSite(target.Body, target.Latitude, System.Math.Atan2(System.Math.Sin(target.Longitude), System.Math.Cos(target.Longitude)));
            }

            state.Target = target.Kind == TargetKind.None ? PlanTarget.None : target;
            return true;
        }
    }
}

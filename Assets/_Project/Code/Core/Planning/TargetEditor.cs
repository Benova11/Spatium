using Spatium.Core.Bodies;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The reference <see cref="ITargetEditor"/>: writes <c>VehicleState.Target</c> after checking the body exists (and, for a site,
    /// that the latitude is within ±90° and both angles are finite; the longitude is wrapped to (−π, π]).
    /// </summary>
    public sealed class TargetEditor : ITargetEditor
    {
        readonly UniverseState _universe;
        readonly IBodyCatalog _catalog;

        public TargetEditor(UniverseState universe, IBodyCatalog catalog)
        {
            _universe = universe;
            _catalog = catalog;
        }

        public bool SetTarget(VehicleId vehicle, PlanTarget target)
        {
            if (!_universe.TryGetVehicle(vehicle, out VehicleState state))
            {
                return false;
            }

            if ((target.Kind == TargetKind.Body || target.Kind == TargetKind.Site) && !_catalog.Contains(target.Body))
            {
                return false;
            }

            if (target.Kind == TargetKind.Site)
            {
                if (!(System.Math.Abs(target.Latitude) <= 0.5 * System.Math.PI) || double.IsNaN(target.Longitude) || double.IsInfinity(target.Longitude))
                {
                    return false;
                }

                target = PlanTarget.ForSite(target.Body, target.Latitude, System.Math.Atan2(System.Math.Sin(target.Longitude), System.Math.Cos(target.Longitude)));
            }

            state.Target = target.Kind == TargetKind.None ? PlanTarget.None : target;
            return true;
        }

        public bool ClearTarget(VehicleId vehicle) => SetTarget(vehicle, PlanTarget.None);
    }
}

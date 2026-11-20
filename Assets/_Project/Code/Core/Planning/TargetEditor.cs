using Spatium.Core.Bodies;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>The reference <see cref="ITargetEditor"/>: writes <c>VehicleState.Target</c> after checking the body exists.</summary>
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

            if (target.Kind == TargetKind.Body && !_catalog.Contains(target.Body))
            {
                return false;
            }

            state.Target = target.Kind == TargetKind.None ? PlanTarget.None : target;
            return true;
        }

        public bool ClearTarget(VehicleId vehicle) => SetTarget(vehicle, PlanTarget.None);
    }
}

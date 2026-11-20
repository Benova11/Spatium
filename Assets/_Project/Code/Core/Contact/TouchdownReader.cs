using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>The reference <see cref="ITouchdownReader"/>: serves each vehicle's <see cref="VehicleState.GroundContact"/>.</summary>
    public sealed class TouchdownReader : ITouchdownReader
    {
        readonly UniverseState _universe;

        public TouchdownReader(UniverseState universe)
        {
            _universe = universe;
        }

        public bool TryGetContact(VehicleId vehicle, out IGroundContactReader contact)
        {
            bool found = _universe.TryGetVehicle(vehicle, out VehicleState state);
            contact = found ? state.GroundContact : null;
            return found;
        }

        public bool TryGetLastTouchdown(VehicleId vehicle, out TouchdownReport report)
        {
            report = _universe.TryGetVehicle(vehicle, out VehicleState state) ? state.GroundContact.LastReport : null;
            return report != null;
        }
    }
}

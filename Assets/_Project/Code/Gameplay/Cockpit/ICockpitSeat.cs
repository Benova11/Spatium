using Spatium.Gameplay.Vehicles;
using UnityEngine;

namespace Spatium.Gameplay.Cockpit
{
    /// <summary>
    /// The commander's seat on the active vehicle this frame (return UX §11.1), read-only: offered whenever the active vehicle carries a
    /// crewed part with an interior and the part is drawn.
    /// </summary>
    public interface ICockpitSeat
    {
        bool Available { get; }

        /// <summary>The vehicle the seat is in; default when not available.</summary>
        Spatium.Core.Vehicles.VehicleId Vehicle { get; }

        /// <summary>The seat's part id (its interior's key); empty when not available.</summary>
        string PartId { get; }

        /// <summary>The seat's part view (whose art root the interior parents to); null when not available.</summary>
        PartView Part { get; }

        /// <summary>The interior prefab for the part; null when not available.</summary>
        CockpitInteriorView Interior { get; }

        /// <summary>The eye's scene pose (position; forward and up as a rotation); false when not available.</summary>
        bool TryGetEye(out Vector3 position, out Quaternion rotation);
    }
}

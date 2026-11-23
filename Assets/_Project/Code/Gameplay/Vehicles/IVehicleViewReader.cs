namespace Spatium.Gameplay.Vehicles
{
    /// <summary>The vehicle views on screen this frame, read-only (the cockpit attaches its interior to the capsule's part view).</summary>
    public interface IVehicleViewReader
    {
        /// <summary>The view of a vehicle's part instance, if the vehicle is drawn this frame.</summary>
        bool TryGetPart(int vehicleId, int partInstanceId, out PartView part);
    }
}

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// The vehicle views drawn this frame, for the presenters that dress them after the vehicles presenter has posed them — the
    /// floating capsule's bob, the entry plasma, the splash (a lookup, not a reader: those presenters drive the view's setters). They
    /// run after <see cref="VehiclesPresenter"/> in the written-out frame order: the pose has that one writer, the float a decoration on it.
    /// </summary>
    public interface IVehicleViewLookup
    {
        /// <summary>The view of a vehicle, if it is drawn this frame (its parts in the vehicle's part order).</summary>
        bool TryGetVehicle(int vehicleId, out VehicleView view);
    }
}

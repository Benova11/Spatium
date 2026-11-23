namespace Spatium.Gameplay.Vehicles
{
    /// <summary>The vehicle views on screen this frame, read-only (the cockpit attaches its interior to the capsule's part view).</summary>
    public interface IVehicleViewReader
    {
        /// <summary>The view of a vehicle's part instance, if the vehicle is drawn this frame.</summary>
        bool TryGetPart(int vehicleId, int partInstanceId, out PartView part);

        /// <summary>The view of a vehicle, if it is drawn this frame (its parts in the vehicle's part order).</summary>
        bool TryGetVehicle(int vehicleId, out VehicleView view);
    }
}

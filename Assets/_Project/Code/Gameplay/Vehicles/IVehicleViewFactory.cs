namespace Spatium.Gameplay.Vehicles
{
    /// <summary>Creates and recycles vehicle and part views (rules §7: no scattered Instantiate/Destroy).</summary>
    public interface IVehicleViewFactory
    {
        VehicleView CreateVehicle(string name);

        PartView AcquirePart(string partId, int instanceId);

        void Release(VehicleView vehicle);

        void ReleaseParts(VehicleView vehicle);
    }
}

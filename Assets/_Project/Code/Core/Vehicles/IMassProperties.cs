namespace Spatium.Core.Vehicles
{
    /// <summary>Computes a vehicle's mass properties from its parts, cached on the vehicle until invalidated.</summary>
    public interface IMassProperties
    {
        /// <summary>The vehicle's current mass properties (recomputed only if its cache is stale).</summary>
        MassProperties Get(VehicleState vehicle);
    }
}

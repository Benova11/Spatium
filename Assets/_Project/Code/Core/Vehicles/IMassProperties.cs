namespace Spatium.Core.Vehicles
{
    /// <summary>Computes a vehicle's mass properties from its parts, cached on the vehicle until invalidated.</summary>
    public interface IMassProperties
    {
        /// <summary>The vehicle's current mass properties (recomputed only if its cache is stale).</summary>
        MassProperties Get(VehicleState vehicle);

        /// <summary>
        /// The properties the vehicle's state vector was last built on: the cached value even when stale (propulsion has
        /// drained propellant this step but the position is still the step-start centre of mass); computed if there is none.
        /// </summary>
        MassProperties AsBuilt(VehicleState vehicle);
    }
}

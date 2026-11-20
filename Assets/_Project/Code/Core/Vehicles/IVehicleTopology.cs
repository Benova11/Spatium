namespace Spatium.Core.Vehicles
{
    /// <summary>The part tree's derived indices: parents and decoupled sections (which tanks an engine can reach).</summary>
    public interface IVehicleTopology
    {
        /// <summary>The vehicle's topology, rebuilt first if the part set changed.</summary>
        VehicleTopologyCache Get(VehicleState vehicle);
    }
}

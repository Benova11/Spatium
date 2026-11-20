namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Resource access by decoupled section (spec §5: an engine draws from every tank in its section, drained in
    /// proportion to content). Sections come from <see cref="IVehicleTopology"/>.
    /// </summary>
    public interface IPropellantSource
    {
        /// <summary>Total of <paramref name="resource"/> in the section's tanks, kg.</summary>
        double Available(VehicleState vehicle, int section, ResourceId resource);

        /// <summary>
        /// Removes <paramref name="amount"/> kg of <paramref name="resource"/> from the section's tanks, each in proportion
        /// to its content; returns what was actually drawn (less if the section runs short).
        /// </summary>
        double Draw(VehicleState vehicle, int section, ResourceId resource, double amount);
    }
}

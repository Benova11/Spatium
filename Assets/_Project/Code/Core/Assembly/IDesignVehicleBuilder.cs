using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Turns a design into what the flight's services read: its blueprint (through <see cref="IDesignBlueprintConverter"/>)
    /// and detached vehicle states built from it by the factory's own rules (<see cref="BlueprintAssembly"/>), never added
    /// to a universe.
    /// </summary>
    public interface IDesignVehicleBuilder
    {
        /// <summary>The blueprint and geometry of <paramref name="design"/> (the geometry version kept while placements are unchanged).</summary>
        DesignVehicle Build(VehicleDesign design);

        /// <summary>
        /// A fresh detached vehicle state of <paramref name="vehicle"/> (tanks as loaded, clamps holding, nothing fired; at the
        /// origin with identity attitude, so its vehicle frame is the BCI axes). Each call builds a new one: callers may mutate it.
        /// </summary>
        VehicleState Instantiate(DesignVehicle vehicle);
    }
}

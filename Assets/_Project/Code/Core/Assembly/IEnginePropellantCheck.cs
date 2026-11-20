using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>The engines of a vehicle that cannot draw one of their propellants from their section (the checklist's caution).</summary>
    public interface IEnginePropellantCheck
    {
        /// <summary>
        /// The instance ids, ascending, of <paramref name="vehicle"/>'s engines with a propellant their section holds none of
        /// (<see cref="IPropellantSource.Available"/> is 0).
        /// </summary>
        List<int> EnginesWithoutPropellant(VehicleState vehicle);
    }
}

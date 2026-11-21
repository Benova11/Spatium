using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// DESCENT's engage conditions (<see cref="DescentAvailability"/>; UX §6.2): the first one that fails on the vehicle now, with
    /// its numbers.
    /// </summary>
    public interface IDescentAvailability
    {
        /// <summary>The first failing engage condition for <paramref name="vehicle"/> at <paramref name="now"/>; <see cref="ProgramRefusal.None"/> when it may engage.</summary>
        ProgramRefusal Check(IVehicleReader vehicle, double now);
    }
}

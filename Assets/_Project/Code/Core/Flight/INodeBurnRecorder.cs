using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// Keeps <see cref="VehicleState.BurnRecord"/> (<see cref="NodeBurnRecorder"/>): run by <see cref="GuidancePhase"/> for every vehicle
    /// each step, before the program's (it reads the state the last step left).
    /// </summary>
    public interface INodeBurnRecorder
    {
        /// <summary>Records the start of a node burn on <paramref name="vehicle"/> at <paramref name="now"/> if one has just begun.</summary>
        void Record(VehicleState vehicle, double now);
    }
}

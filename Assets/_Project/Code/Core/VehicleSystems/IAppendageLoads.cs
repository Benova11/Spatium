using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// Deployed appendages against their load limit (UX living-vehicle §17.4; brief §8: wings 0.5 g): a solar wing or antenna not fully
    /// stowed while the sensed acceleration is above its limit is torn off through the part-loss path
    /// (<see cref="DestructionCause.AppendageOverload"/>).
    /// </summary>
    public interface IAppendageLoads
    {
        void Check(UniverseState universe, VehicleState vehicle, double time);
    }
}

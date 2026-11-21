using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The staging rules (UX return-and-entry §3), one home, pure: how a stage request becomes activations. Run by
    /// <see cref="ControlPhase"/> once per vehicle per step; the state is the vehicle's saved <see cref="StagingState"/>.
    /// </summary>
    public interface IStagingRules
    {
        /// <summary>
        /// Acts on <paramref name="input"/>'s stage requests for <paramref name="vehicle"/> at <paramref name="time"/>: an owed pair
        /// ignition first, then a new request — a program's fires the next activation (counted only if it fires), a pilot's is
        /// consumed and goes through the pair, lock-out and confirm-to-drop rules.
        /// </summary>
        void Apply(UniverseState universe, VehicleState vehicle, in ControlInput input, double time);
    }
}

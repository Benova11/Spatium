using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Structure
{
    /// <summary>
    /// Computes the internal loads at a vehicle's connections from the step's forces (ADR-0018). The rigid model is the
    /// first implementation; a flex model can follow behind the same contract.
    /// </summary>
    public interface IStructuralModel
    {
        /// <summary>
        /// Fills <paramref name="into"/> with the load and utilisation at every connection of <paramref name="vehicle"/>
        /// for this step's forces (its <see cref="ForceAccumulator"/> after the force phases, the per-part records of step
        /// <paramref name="context"/>'s index and the gravity sample). Does not change the vehicle.
        /// </summary>
        void Evaluate(VehicleState vehicle, in StepContext context, StructuralLoads into);
    }
}

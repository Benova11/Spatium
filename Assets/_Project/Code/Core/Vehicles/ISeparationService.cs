using Spatium.Core.Simulation;

namespace Spatium.Core.Vehicles
{
    /// <summary>Splits a vehicle in two at one connection (staging, structural break), conserving momentum.</summary>
    public interface ISeparationService
    {
        /// <summary>
        /// Cuts the connection between the part <paramref name="childPartInstanceId"/> and its parent. Both halves keep
        /// the rigid body's motion (linear and angular momentum conserved), then <paramref name="ejectionImpulse"/> (N·s)
        /// pushes them apart along the connection axis at the connection point. The half with the highest-priority
        /// command module (ties: the half with the root) keeps the vehicle's id and object; the other becomes a new
        /// vehicle in the universe. Raises <see cref="VehicleCreated"/> and <see cref="StageSeparated"/>.
        /// </summary>
        /// <returns>The new vehicle.</returns>
        VehicleState Separate(UniverseState universe, VehicleState vehicle, int childPartInstanceId, double ejectionImpulse);
    }
}

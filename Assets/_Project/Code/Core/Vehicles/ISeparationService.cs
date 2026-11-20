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
        /// vehicle in the universe. A held vehicle (on the pad, landed) stays held only in the piece that still carries its
        /// support (its clamps, else its ground contact); the other piece flies (<see cref="SituationChanged"/> when that is
        /// the piece keeping the id). Raises <see cref="VehicleCreated"/> and <see cref="StageSeparated"/>.
        /// </summary>
        /// <returns>The new vehicle.</returns>
        VehicleState Separate(UniverseState universe, VehicleState vehicle, int childPartInstanceId, double ejectionImpulse);

        /// <summary>
        /// A structural failure of the connection between <paramref name="childPartInstanceId"/> and its parent: the same
        /// split with no ejection impulse (the pieces keep the rigid body's motion; linear and angular momentum conserved),
        /// which piece keeps the id decided as in <see cref="Separate"/>. Each piece's stage list becomes the subset of
        /// activations whose parts it still has (empty activations removed, the current stage index adjusted), and both
        /// count the break in <see cref="VehicleState.StructuralBreaks"/>. A held vehicle's pieces are held or freed as in
        /// <see cref="Separate"/>. Raises <see cref="VehicleCreated"/> (no <see cref="StageSeparated"/>: nothing was staged).
        /// </summary>
        /// <returns>The new vehicle.</returns>
        VehicleState Break(UniverseState universe, VehicleState vehicle, int childPartInstanceId);
    }
}

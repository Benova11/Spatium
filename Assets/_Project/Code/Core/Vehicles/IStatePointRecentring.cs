using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Keeps a vehicle's state point on its centre of mass when its mass changes inside the rigid body — propellant drawn,
    /// a stage split off, later RCS or boil-off. The one rule every mass change uses (ADR-0018).
    /// </summary>
    public interface IStatePointRecentring
    {
        /// <summary>
        /// Moves <see cref="VehicleState.Position"/> and <see cref="VehicleState.Velocity"/> from the material point at
        /// <paramref name="previousCentreOfMass"/> (vehicle frame) to the vehicle's current centre of mass, carrying the rigid
        /// body's motion: Δr = R·Δc, Δv = R·(ω × Δc), Δc the centre of mass's move in the vehicle frame. Every material
        /// point keeps its position and velocity, so the change applies no impulse to the structure.
        /// </summary>
        void Recentre(VehicleState vehicle, Vector3d previousCentreOfMass);
    }
}

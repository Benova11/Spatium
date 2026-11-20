namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Where a vehicle's mass sits part by part, by the same mass model as <see cref="IMassProperties"/> (the structural
    /// model cuts the vehicle at its connections and needs each side's mass, first moment and inertia).
    /// </summary>
    public interface IPartMassDistribution
    {
        /// <summary>The part at <paramref name="partIndex"/>'s mass, centre of mass and inertia about it, with its current resources.</summary>
        PartMass PartMass(VehicleState vehicle, int partIndex);
    }
}

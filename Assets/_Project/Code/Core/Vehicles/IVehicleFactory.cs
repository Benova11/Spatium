namespace Spatium.Core.Vehicles
{
    /// <summary>Builds vehicles from blueprints into the session's universe.</summary>
    public interface IVehicleFactory
    {
        /// <summary>
        /// Builds a vehicle from <paramref name="blueprint"/> at <paramref name="placement"/>, gives it a new id, adds it to
        /// the universe (making it active if none is) and raises <c>VehicleCreated</c>. Tanks start full. Throws if
        /// the blueprint is not a single tree or names an unknown part.
        /// </summary>
        VehicleState Create(VehicleBlueprint blueprint, in VehiclePlacement placement);
    }
}

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A stage's role label (UX return-and-entry §6.3: <c>S9 DESCENT</c>, <c>S11 RETURN</c>) — the one home: the role the vehicle's
    /// author gave the activation (<see cref="VehicleState.StageRoles"/>), else the default derived from its parts by one table
    /// (<see cref="StageRoles"/>). Upper case, no allocation (authored strings or constants); main thread.
    /// </summary>
    public interface IStageRoles
    {
        /// <summary>The role of activation <paramref name="activation"/> of <paramref name="vehicle"/>; empty for an unknown one.</summary>
        string RoleOf(VehicleId vehicle, int activation);

        /// <summary>The same for a vehicle not in the universe (the assembly screen's).</summary>
        string RoleOf(VehicleState vehicle, int activation);
    }
}

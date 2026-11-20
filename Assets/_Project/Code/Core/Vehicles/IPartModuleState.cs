namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// One module's mutable runtime state (plain data), parallel to <see cref="PartDefinition.Modules"/>. Created by its
    /// definition (<see cref="IPartModuleDefinition.CreateState"/>); written only by phases and vehicle services.
    /// </summary>
    public interface IPartModuleState : IPartModuleReader
    {
    }
}

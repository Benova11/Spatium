namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Read-only view of one module's runtime state. Views test for the typed readers
    /// (<see cref="IEngineModuleReader"/>, <see cref="ITankModuleReader"/>, …) they present.
    /// </summary>
    public interface IPartModuleReader
    {
    }
}

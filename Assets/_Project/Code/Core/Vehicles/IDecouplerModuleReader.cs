namespace Spatium.Core.Vehicles
{
    /// <summary>Read-only decoupler state.</summary>
    public interface IDecouplerModuleReader : IPartModuleReader
    {
        bool Fired { get; }
    }
}

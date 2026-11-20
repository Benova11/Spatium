namespace Spatium.Core.Vehicles
{
    /// <summary>Read-only launch clamp state.</summary>
    public interface ILaunchClampModuleReader : IPartModuleReader
    {
        bool Released { get; }
    }
}

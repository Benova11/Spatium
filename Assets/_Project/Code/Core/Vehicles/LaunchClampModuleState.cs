namespace Spatium.Core.Vehicles
{
    /// <summary>A launch clamp's runtime state.</summary>
    public sealed class LaunchClampModuleState : IPartModuleState, ILaunchClampModuleReader
    {
        public bool Released { get; set; }
    }
}

namespace Spatium.Core.Vehicles
{
    /// <summary>A launch clamp: holds the vehicle (<see cref="Situation.Prelaunch"/>) until its stage releases it.</summary>
    public sealed class LaunchClampModuleDefinition : IPartModuleDefinition
    {
        public IPartModuleState CreateState() => new LaunchClampModuleState();
    }
}

namespace Spatium.Core.Vehicles
{
    /// <summary>A decoupler's runtime state.</summary>
    public sealed class DecouplerModuleState : IPartModuleState, IDecouplerModuleReader
    {
        public bool Fired { get; set; }
    }
}

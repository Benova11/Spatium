namespace Spatium.Core.Vehicles
{
    /// <summary>The state of a module with no runtime state yet (Null Object; immutable, so one instance is shared).</summary>
    public sealed class PassiveModuleState : IPartModuleState
    {
        PassiveModuleState()
        {
        }

        public static PassiveModuleState Instance { get; } = new PassiveModuleState();
    }
}

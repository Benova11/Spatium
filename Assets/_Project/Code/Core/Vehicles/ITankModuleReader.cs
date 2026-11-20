namespace Spatium.Core.Vehicles
{
    /// <summary>Read-only tank state (resource and capacity are on the definition).</summary>
    public interface ITankModuleReader : IPartModuleReader
    {
        /// <summary>Contents, kg.</summary>
        double Amount { get; }
    }
}

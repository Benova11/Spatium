namespace Spatium.Services.Runtime
{
    /// <summary>Where the game keeps its files, decided once at boot (rules §10: environment state is read once).</summary>
    public interface IStoragePaths
    {
        /// <summary>The folder craft files live in (absolute).</summary>
        string CraftDirectory { get; }
    }
}

namespace Spatium.Services.Runtime
{
    /// <summary>Where the game keeps its files, decided once at boot (rules §10: environment state is read once).</summary>
    public interface IStoragePaths
    {
        /// <summary>The folder craft files live in (absolute).</summary>
        string CraftDirectory { get; }

        /// <summary>The folder flight saves live in (absolute; S6 T5).</summary>
        string SaveDirectory { get; }

        /// <summary>The folder the player's settings file lives in (absolute; S6 T6b): under the same root, so a headless run's is isolated too.</summary>
        string SettingsDirectory { get; }

        /// <summary>The folder playtest session logs go in (absolute; S8 T7): <c>playtest/</c> under the same root.</summary>
        string PlaytestDirectory { get; }
    }
}

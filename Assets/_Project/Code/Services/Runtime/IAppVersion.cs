namespace Spatium.Services.Runtime
{
    /// <summary>The game's version string, read once (the entry screen shows it; craft files record it).</summary>
    public interface IAppVersion
    {
        string Version { get; }
    }
}

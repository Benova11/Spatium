namespace Spatium.Services.Runtime
{
    /// <summary>The process's start-up choices, read once from the command line (global rule: DIP — environment state is read once).</summary>
    public interface IStartupOptions
    {
        /// <summary>Where the game flow goes after boot.</summary>
        StartScreen StartAt { get; }
    }
}

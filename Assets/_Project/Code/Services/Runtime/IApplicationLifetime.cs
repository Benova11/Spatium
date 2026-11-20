namespace Spatium.Services.Runtime
{
    /// <summary>The application's own lifetime, wrapped (rules §10): quitting the game.</summary>
    public interface IApplicationLifetime
    {
        /// <summary>Quits the player; in the editor, leaves play mode.</summary>
        void Quit();
    }
}

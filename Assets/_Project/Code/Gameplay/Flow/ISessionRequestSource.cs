namespace Spatium.Gameplay.Flow
{
    /// <summary>The request the running (or loading) sandbox session was started with. Read by the sandbox's startup commands.</summary>
    public interface ISessionRequestSource
    {
        /// <summary>The current session request; set by the game flow before the sandbox scene loads.</summary>
        SessionRequest CurrentSession { get; }
    }
}

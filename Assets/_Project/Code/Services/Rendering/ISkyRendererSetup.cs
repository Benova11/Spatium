namespace Spatium.Services.Rendering
{
    /// <summary>
    /// The sky adapter's one-time setup (rules §3: startup lives in commands, never in <c>Awake</c>): takes a private copy
    /// of the sky volume's profile and binds the scene's static lighting sky to it (ADR-0021). Held only by the session's
    /// start command; must run before any <see cref="ISkyRenderer"/> call.
    /// </summary>
    public interface ISkyRendererSetup
    {
        void Initialize();
    }
}

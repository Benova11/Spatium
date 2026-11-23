namespace Spatium.Gameplay.Flow
{
    /// <summary>
    /// Replaces the running session's request without a scene change (S6 T6b): a loaded save's launch section makes the loaded flight's launch
    /// the session's — so <c>Revert to launch</c> (when the flight's launch autosave is gone), <c>Revert to assembly</c> and the hall's return
    /// work after a load from another session.
    /// </summary>
    public interface ISessionRequestUpdate
    {
        /// <summary>The running session now flies <paramref name="launch"/>'s flight (a launch request: it loads no save).</summary>
        void Adopt(SessionRequest launch);
    }
}

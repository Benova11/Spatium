namespace Spatium.Gameplay.Session
{
    /// <summary>Session-level commands from the HUD, keys and scripted runs (design §3: the sandbox's revert-to-launch).</summary>
    public interface ISessionCommands
    {
        /// <summary>
        /// Restarts the sandbox session from the pad: the game flow loads the sandbox scene afresh, so this session's
        /// scene and scope — and everything they own — are torn down and rebuilt. Further calls while one is under way
        /// are ignored.
        /// </summary>
        void RevertToLaunch();
    }
}

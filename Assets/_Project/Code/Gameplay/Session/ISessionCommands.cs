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

        /// <summary>
        /// Discards this flight and returns to the assembly hall with the vehicle as it was launched (the "as launched"
        /// design; a copy of the stock vehicle for a stock flight). Button only — no key (UX §15.4); the UI asks for
        /// confirmation first. Further calls while a revert is under way are ignored.
        /// </summary>
        void RevertToAssembly();

        /// <summary>Leaves the flight for the entry screen (the flight menu's Exit). Further calls while a move is under way are ignored.</summary>
        void ExitToEntry();

        /// <summary>True when the session was launched from the assembly hall (its revert goes back to the design as launched).</summary>
        bool CameFromAssembly { get; }
    }
}

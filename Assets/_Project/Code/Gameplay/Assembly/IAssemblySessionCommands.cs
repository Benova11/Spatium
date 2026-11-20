namespace Spatium.Gameplay.Assembly
{
    /// <summary>Leaving the hall (UX §12): launch the design, or go back to the entry screen. For the UI's top bar, keys and scripted runs.</summary>
    public interface IAssemblySessionCommands
    {
        /// <summary>
        /// Launches the vehicle (<c>Ctrl+Enter</c>): its blueprint goes to the pad and the design is kept "as launched" for
        /// <c>Revert to assembly</c>. Launch does not save the craft file. The checklist's blockers are the UI's to enforce
        /// (UX §9: they disable the button); this refuses only a hall with no vehicle. False when refused or already leaving.
        /// </summary>
        bool Launch();

        /// <summary>Back to the entry screen; the design stays as the last edited one.</summary>
        void ExitToEntry();
    }
}

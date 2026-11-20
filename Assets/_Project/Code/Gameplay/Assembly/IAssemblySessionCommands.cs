using Spatium.Core.Assembly;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>Leaving the hall (UX §12): launch the design, or go back to the entry screen. For the UI's top bar, keys and scripted runs.</summary>
    public interface IAssemblySessionCommands
    {
        /// <summary>
        /// Launches the vehicle (<c>Ctrl+Enter</c>, the Launch button): its blueprint goes to the pad and the design is kept "as
        /// launched" for <c>Revert to assembly</c>. Launch does not save the craft file. Refused — nothing changes — for an
        /// empty hall, a design with checklist blockers (<see cref="ILaunchReadiness"/>, the one home of that rule), while the
        /// hall is already being left, or when the app is busy with another move; the verdict says which (it converts to
        /// <c>bool</c>: true when launching).
        /// </summary>
        LaunchVerdict Launch();

        /// <summary>Back to the entry screen; the design stays as the last edited one.</summary>
        void ExitToEntry();
    }
}

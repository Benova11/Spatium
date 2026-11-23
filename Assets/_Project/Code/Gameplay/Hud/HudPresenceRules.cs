using Spatium.Core.Flight;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The quiet HUD's exception (UX gate S6 should-fix 5): while a program or a hint waits on the pilot's key, the stage prompt and the HOLD
    /// row stay at full strength — the quiet HUD never fades the line a waiting prompt points at. Pure.
    /// </summary>
    public static class HudPresenceRules
    {
        /// <summary>
        /// A key is awaited: a hint is up (each names its keys), a program holds for the pilot (EXEC's STAGE wait), ENTRY's PREP checklist is
        /// open (SPACE jettisons, Alt+ keys orient and arm), or a drop's confirm is armed (the second SPACE).
        /// </summary>
        public static bool WaitingOnKey(in ProgramStatus program, in StagingNext staging, HintKind hint) =>
            hint != HintKind.None
            || (program.IsRunning && program.State == ProgramState.Hold)
            || (program.IsRunning && program.Phase == ProgramPhase.EntryPrep)
            || staging.ConfirmArmed;
    }
}

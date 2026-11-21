namespace Spatium.Core.Flight
{
    /// <summary>
    /// Who sent a stage request (<see cref="ControlInput.StageSource"/>): the pilot's requests go through the staging rules (pair,
    /// lock-out, confirm-to-drop: <see cref="StagingRules"/>); a flight program's own staging (the ascent's) is exempt and fires
    /// one activation per step as before — bounded by the payload marker, which the program itself keeps.
    /// </summary>
    public enum StageRequestSource
    {
        /// <summary>The pilot (SPACE, the HUD, scripted runs; also SPACE passed on in EXEC's STAGE).</summary>
        Pilot = 0,

        /// <summary>A flight program staging on its own (the ascent).</summary>
        Program = 1,
    }
}

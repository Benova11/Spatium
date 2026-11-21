namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// A landing leg as the HUD's LEGS glyphs show it (planning UX §7.2, §12 <c>legs[].state</c>): stowed short tick, deploying ring
    /// at 50 %, down ring, loaded (contact) filled, bottomed X. The order is the summary's precedence (the worst leg names the row).
    /// </summary>
    public enum LegState
    {
        Stowed = 0,
        Stowing = 1,
        Deploying = 2,
        Down = 3,
        Loaded = 4,
        Bottomed = 5,
    }
}

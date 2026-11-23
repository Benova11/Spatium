namespace Spatium.UI.Hud
{
    /// <summary>
    /// Where the HUD's right-column stack ends (ORBIT, TARGET, BURN, PROGRAM), for a panel that must sit below it (gate S6 blocker 4: the
    /// map's node panel). Panel pixels: the HUD and the map overlay share one panel.
    /// </summary>
    public interface IHudColumnBounds
    {
        /// <summary>The right column's bottom edge, panel pixels from the top; NaN before the HUD has laid out.</summary>
        float RightColumnBottom { get; }
    }
}

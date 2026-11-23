using Spatium.Gameplay.Hud;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// Which instrument block the cluster's right side shows for each <see cref="HudColumn"/> (UX return-and-entry §9.1: the entry column
    /// replaces the landing column) — the one table; presenters ask it rather than deciding.
    /// </summary>
    static class HudColumnTable
    {
        static readonly bool[] Landing = { false, true, false };
        static readonly bool[] Entry = { false, false, true };

        public static bool ShowsLanding(HudColumn column) => Landing[(int)column];

        public static bool ShowsEntry(HudColumn column) => Entry[(int)column];
    }
}

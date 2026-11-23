namespace Spatium.Gameplay.Hud
{
    /// <summary>The teaching moments (UX return-and-entry §14; the UX gate's pad hint), each worded by the UI's hint table.</summary>
    public enum HintKind
    {
        None,
        FirstLanded,
        FirstReturnNode,
        FirstCorridorGauge,
        FirstReturnCoast,
        EntryPrep,
        Capture,
        SkipCue,
        DrogueSafe,

        /// <summary>On the pad before launch (UX gate, the first 30 seconds): G, SPACE and <c>;</c>.</summary>
        Pad,
    }
}

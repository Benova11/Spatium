namespace Spatium.Gameplay.Hud
{
    /// <summary>The teaching moments (UX return-and-entry §14; the UX gate's pad hint; living vehicle §13), each worded by the UI's hint table.</summary>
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
        /// <summary>Living vehicle §13 #1: the first coast with the solar wings stowed (they could deploy now).</summary>
        WingsStowed,
        /// <summary>§13 #2: the first shadow entry (the body quoted).</summary>
        FirstShadow,
        /// <summary>§13 #3: the first loss of signal behind a body (the body quoted).</summary>
        FirstLosBehindBody,
        /// <summary>§13 #4: the first dead-band change.</summary>
        FirstDeadBand,
        /// <summary>§13 #5: the first landing on an airless body with the wings under half their output.</summary>
        LandedWingsLow,
        /// <summary>§13 #6: the first stop of CO2 removal.</summary>
        CarbonDioxideRemovalStopped,
        /// <summary>§13 #8: the first jettison confirm that leaves the capsule short of its recovery (earlier than EI − 1h 50m).</summary>
        EarlyJettison,
        /// <summary>§13 #7: the first autosave after launch (the orbit reached): <c>F5 saves, F9 loads the latest save. Esc lists every save.</c></summary>
        FirstAutosave,
    }
}

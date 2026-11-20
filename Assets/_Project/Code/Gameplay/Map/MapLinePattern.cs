namespace Spatium.Gameplay.Map
{
    /// <summary>A map line's dash (planning UX §3.3: patches are told apart by dash, brightness and label, never hue alone).</summary>
    public enum MapLinePattern
    {
        Solid,

        /// <summary>Long dashes: the current path's later patches (8/6 px).</summary>
        LongDash,

        /// <summary>Short dashes: the planned path (4/4 px).</summary>
        ShortDash,

        /// <summary>Dots: the CA tie, the ghost's SOI.</summary>
        Dotted,
    }
}

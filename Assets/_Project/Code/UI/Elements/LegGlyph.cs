namespace Spatium.UI.Elements
{
    /// <summary>What one LEGS glyph draws (planning UX §7.2), as the painter needs it.</summary>
    public enum LegGlyph
    {
        /// <summary>A short tick: stowed.</summary>
        Stowed,

        /// <summary>A ring drawn to the travel's fraction: deploying or stowing.</summary>
        Moving,

        /// <summary>A ring: down.</summary>
        Down,

        /// <summary>A filled disc: loaded (contact).</summary>
        Loaded,

        /// <summary>An X: bottomed or broken.</summary>
        Bottomed,
    }
}

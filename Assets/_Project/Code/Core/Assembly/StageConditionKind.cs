namespace Spatium.Core.Assembly
{
    /// <summary>What a stage's read-outs assume about its surroundings (stable values: saved in craft files).</summary>
    public enum StageConditionKind
    {
        /// <summary>The launch body's surface for a stage fired on the pad, vacuum otherwise (UX §6.1).</summary>
        Auto = 0,
        /// <summary>At a body's surface: its datum pressure (engines at that back-pressure) and its surface gravity.</summary>
        Surface = 1,
        /// <summary>In vacuum, with a body's surface gravity for TWR.</summary>
        Vacuum = 2,
        /// <summary>
        /// Resolved only, never set on a stage: what <see cref="Auto"/> means for a stage fired on the pad of a body with an
        /// atmosphere — its engines along the reference ascent's pressure (<see cref="ReferenceAscent"/>), Δv = vacuum Δv less
        /// the back-pressure loss on that path; TWR at ignition at the surface pressure.
        /// </summary>
        Ascent = 3,
    }
}

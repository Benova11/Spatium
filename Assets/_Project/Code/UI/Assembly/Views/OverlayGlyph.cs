namespace Spatium.UI.Assembly
{
    /// <summary>The engineering overlay's glyphs (vehicle-assembly UX §7).</summary>
    public enum OverlayGlyph
    {
        /// <summary>Quartered circle, quarters filled: centre of mass, tanks as loaded.</summary>
        ComWet = 0,
        /// <summary>Quartered circle, outline: centre of mass, tanks empty.</summary>
        ComDry = 1,
        /// <summary>Small circle and an arrow along the net thrust: centre of thrust.</summary>
        Cot = 2,
        /// <summary>Open circle with two opposed side chevrons: centre of pressure.</summary>
        Cop = 3,
        /// <summary>A tick on the CoM track (a stage's burnout).</summary>
        TrackTick = 4,
    }
}

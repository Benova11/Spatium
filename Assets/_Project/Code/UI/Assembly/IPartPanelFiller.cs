using Spatium.Gameplay.Assembly;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// Writes <see cref="PartDetails"/> into a <see cref="PartPanelView"/> (vehicle-assembly UX §10) — the part panel and the
    /// catalogue's hover card — and words the sliders' live read-outs.
    /// </summary>
    public interface IPartPanelFiller
    {
        /// <summary>Fills <paramref name="view"/> with <paramref name="part"/>; <paramref name="editable"/> shows the sliders and actions.</summary>
        void Fill(PartPanelView view, PartDetails part, bool editable);

        /// <summary>A resource's loaded / capacity text (<c>140.6 / 281.2 t</c>).</summary>
        string Amount(double mass, double capacity);

        /// <summary>A fraction as the sliders show it (<c>50 %</c>).</summary>
        string Percent(double fraction);
    }
}

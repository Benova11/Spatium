using Spatium.Core.Structure;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The HUD's words for a structural load component — one table, reused string instances (the HUD compares
    /// labels by reference so an unchanged read-out costs nothing).
    /// </summary>
    public static class LoadComponentLabels
    {
        /// <summary>The component's lower-case word; <c>load</c> when none governs.</summary>
        public static string For(LoadComponent component) => component switch
        {
            LoadComponent.Compression => "compression",
            LoadComponent.Tension => "tension",
            LoadComponent.Shear => "shear",
            LoadComponent.Bending => "bending",
            LoadComponent.Torsion => "torsion",
            _ => "load",
        };
    }
}

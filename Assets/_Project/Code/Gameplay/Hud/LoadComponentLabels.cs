using Spatium.Core.Structure;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The HUD's words for a structural load component — one table, reused string instances (the HUD compares
    /// labels by reference so an unchanged read-out costs nothing).
    /// </summary>
    public static class LoadComponentLabels
    {
        // Indexed by LoadComponent: None, Compression, Tension, Shear, Bending, Torsion.
        static readonly string[] Labels = { "load", "compression", "tension", "shear", "bending", "torsion" };

        public static string For(LoadComponent component)
        {
            int index = (int)component;
            return index >= 0 && index < Labels.Length ? Labels[index] : Labels[0];
        }
    }
}

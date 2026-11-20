using Spatium.Core.Bodies;
using Spatium.Core.Terrain;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// The one rule for when a body's ground is drawn by terrain patches instead of the sky's sphere (ADR-0021): the body has a
    /// height field and the focus is below <see cref="TerrainSettings.ActivationAltitude"/>. While the patches draw it, the sky's
    /// sphere sits under the body's lowest ground so it never shows through and the camera never ends up inside it.
    /// </summary>
    public interface ITerrainActivation
    {
        /// <summary>True when <paramref name="body"/>'s patches draw it with the focus <paramref name="altitude"/> m above its datum.</summary>
        bool IsActive(BodyId body, double altitude, out BodyHeightField field);

        /// <summary>The radius the sky should draw <paramref name="body"/>'s ground sphere at for a focus at <paramref name="altitude"/>, m.</summary>
        double SkyGroundRadius(BodyId body, double altitude);
    }
}

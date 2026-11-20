namespace Spatium.Services.Rendering
{
    /// <summary>
    /// Applies a <see cref="GraphicsQualityTier"/> to the renderer (rules §10, §13): the sun's shadows, the HDRP shadow
    /// settings and which sky features may draw. Gameplay never edits a light's shadow settings or a <c>Volume</c> itself.
    /// </summary>
    public interface IGraphicsQualityService
    {
        /// <summary>Makes <paramref name="tier"/> the tier in effect. Run after the sky adapter is initialised.</summary>
        void Apply(GraphicsQualityTier tier);
    }
}

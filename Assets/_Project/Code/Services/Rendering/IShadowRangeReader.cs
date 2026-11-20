namespace Spatium.Services.Rendering
{
    /// <summary>
    /// How far the Sun's shadows reach this frame, m (set through <see cref="ISkyRenderer.SetShadowRange"/>, never below the quality
    /// tier's distance). Terrain patches beyond it do not cast: far casters would stretch the shadow map's depth range until the
    /// near ground shadows itself.
    /// </summary>
    public interface IShadowRangeReader
    {
        float ShadowRange { get; }
    }
}

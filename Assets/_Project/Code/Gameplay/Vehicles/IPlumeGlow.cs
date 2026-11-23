namespace Spatium.Gameplay.Vehicles
{
    /// <summary>The active vehicle's plumes this frame, read-only (<see cref="PlumeLightPresenter"/>): what the camera meters on when they fire.</summary>
    public interface IPlumeGlow
    {
        /// <summary>The brightest plume core's luminance side on, nits (0 when nothing fires or in vacuum it is faint).</summary>
        double CoreLuminance { get; }
    }
}

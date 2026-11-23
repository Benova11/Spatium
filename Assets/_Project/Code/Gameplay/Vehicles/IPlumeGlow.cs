using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>The active vehicle's plumes this frame, read-only (<see cref="PlumeLightPresenter"/>): what the camera meters on when they fire, and the brightest one's light (the launch cloud is lit by it).</summary>
    public interface IPlumeGlow
    {
        /// <summary>The brightest plume core's luminance side on, nits (0 when nothing fires or in vacuum it is faint).</summary>
        double CoreLuminance { get; }

        /// <summary>The brightest plume near the focus as a point source this frame: its luminous intensity, cd (0: nothing fires).</summary>
        float BrightestCandela { get; }

        /// <summary>Where that point source is (scene).</summary>
        Vector3 BrightestPosition { get; }
    }
}

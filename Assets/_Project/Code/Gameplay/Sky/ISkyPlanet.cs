using Spatium.Core.Bodies;

namespace Spatium.Gameplay.Sky
{
    /// <summary>The sky's planet this frame, read-only (set by <see cref="SkyPresenter"/>).</summary>
    public interface ISkyPlanet
    {
        BodyId Planet { get; }

        /// <summary>The planet has no air (the airless meter and its ground bounce apply).</summary>
        bool Airless { get; }

        /// <summary>The planet changed this frame (the exposure starts over).</summary>
        bool Changed { get; }
    }
}

using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Gameplay.Bodies
{
    /// <summary>The body services presenters use together, as one dependency (catalog, ephemeris, frames).</summary>
    public interface ISolarSystem
    {
        IBodyCatalog Bodies { get; }

        IEphemeris Ephemeris { get; }

        IBodyFrames Frames { get; }

        /// <summary>A point given in <paramref name="body"/>'s inertial frame, expressed relative to the root body.</summary>
        Vector3d PositionInRoot(BodyId body, Vector3d position, double time);
    }
}

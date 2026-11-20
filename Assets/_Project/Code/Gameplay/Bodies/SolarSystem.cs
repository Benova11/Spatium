using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Gameplay.Bodies
{
    /// <inheritdoc />
    public sealed class SolarSystem : ISolarSystem
    {
        public SolarSystem(IBodyCatalog bodies, IEphemeris ephemeris, IBodyFrames frames)
        {
            Bodies = bodies;
            Ephemeris = ephemeris;
            Frames = frames;
        }

        public IBodyCatalog Bodies { get; }

        public IEphemeris Ephemeris { get; }

        public IBodyFrames Frames { get; }

        public Vector3d PositionInRoot(BodyId body, Vector3d position, double time)
        {
            return body == Bodies.Root ? position : Ephemeris.StateRelativeTo(body, Bodies.Root, time).Position + position;
        }
    }
}

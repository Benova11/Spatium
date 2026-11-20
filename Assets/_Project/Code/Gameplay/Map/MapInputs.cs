using Spatium.Core.Orbits;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Map
{
    /// <summary>The map's inputs as one dependency: session keys, camera controls, orbit geometry and the frame's origin (its render time).</summary>
    public sealed class MapInputs
    {
        public MapInputs(ISessionInput session, ICameraInput camera, IOrbitMath orbits, Spatium.Gameplay.Space.IFloatingOrigin origin)
        {
            Session = session;
            Camera = camera;
            Orbits = orbits;
            Origin = origin;
        }

        public ISessionInput Session { get; }

        public ICameraInput Camera { get; }

        public IOrbitMath Orbits { get; }

        public Spatium.Gameplay.Space.IFloatingOrigin Origin { get; }
    }
}

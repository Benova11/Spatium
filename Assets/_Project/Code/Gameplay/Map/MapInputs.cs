using Spatium.Core.Orbits;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Map
{
    /// <summary>The map's inputs as one dependency: session keys, camera controls and orbit geometry.</summary>
    public sealed class MapInputs
    {
        public MapInputs(ISessionInput session, ICameraInput camera, IOrbitMath orbits)
        {
            Session = session;
            Camera = camera;
            Orbits = orbits;
        }

        public ISessionInput Session { get; }

        public ICameraInput Camera { get; }

        public IOrbitMath Orbits { get; }
    }
}

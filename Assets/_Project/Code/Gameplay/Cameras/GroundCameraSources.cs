using Spatium.Core.Terrain;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Space;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>
    /// What the flight camera reads near the ground (planning UX §7.7; rules §1, one facade): the landing read model (radar altitude,
    /// surface heading), Core's surface query and the floating origin (terrain under the camera), and the session keys (<c>V</c>).
    /// </summary>
    public sealed class GroundCameraSources
    {
        public GroundCameraSources(ILandingHudModel landing, ISurfaceQuery surface, IFloatingOrigin origin, ISessionInput session)
        {
            Landing = landing;
            Surface = surface;
            Origin = origin;
            Session = session;
        }

        public ILandingHudModel Landing { get; }
        public ISurfaceQuery Surface { get; }
        public IFloatingOrigin Origin { get; }
        public ISessionInput Session { get; }
    }
}

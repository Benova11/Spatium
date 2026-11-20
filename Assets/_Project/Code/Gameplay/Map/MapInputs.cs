using Spatium.Core.Orbits;
using Spatium.Gameplay.Space;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// The map camera's inputs as one dependency: session keys, camera controls, the planning keys (<c>Home</c>), the plan
    /// layer (drawn extent, wheel use), orbit geometry and the frame's origin (its render time).
    /// </summary>
    public sealed class MapInputs
    {
        public MapInputs(ISessionInput session, ICameraInput camera, IPlanningInput planning, IMapPlanLayer planLayer, IOrbitMath orbits,
            IFloatingOrigin origin)
        {
            Session = session;
            Camera = camera;
            Planning = planning;
            PlanLayer = planLayer;
            Orbits = orbits;
            Origin = origin;
        }

        public ISessionInput Session { get; }

        public ICameraInput Camera { get; }

        public IPlanningInput Planning { get; }

        public IMapPlanLayer PlanLayer { get; }

        public IOrbitMath Orbits { get; }

        public IFloatingOrigin Origin { get; }
    }
}

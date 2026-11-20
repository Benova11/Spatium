using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Gravity;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// What the DESCENT program reads of the world and the vehicle beyond the shared burn services (rules §1: related
    /// dependencies behind one facade): gravity (the coast for the PDI prediction, g now), body frames and catalog, the terrain
    /// (the site's height), the landing read-outs (radar altitude), contact (pad strokes, the touchdown report), the legs and the
    /// stage figures. Immutable.
    /// </summary>
    public sealed class DescentEnvironment
    {
        public DescentEnvironment(IGravityModel gravity, IBodyFrames frames, IBodyCatalog bodies, ITerrainModel terrain, ISurfaceReadouts surface,
            ITouchdownReader touchdowns, ILandingGearReader gear, IStageStack stages)
        {
            Gravity = gravity;
            Frames = frames;
            Bodies = bodies;
            Terrain = terrain;
            Surface = surface;
            Touchdowns = touchdowns;
            Gear = gear;
            Stages = stages;
        }

        public IGravityModel Gravity { get; }
        public IBodyFrames Frames { get; }
        public IBodyCatalog Bodies { get; }
        public ITerrainModel Terrain { get; }
        public ISurfaceReadouts Surface { get; }
        public ITouchdownReader Touchdowns { get; }
        public ILandingGearReader Gear { get; }
        public IStageStack Stages { get; }
    }
}

using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>What the alert feed reads about vehicles when an event names one, as one dependency: the universe, the stage
    /// stack (which stage a part lights with) and the part query (engine condition, part names).</summary>
    public sealed class AlertVehicleSources
    {
        public AlertVehicleSources(IUniverseReader universe, IStageStack stages, IHudPartQuery parts)
        {
            Universe = universe;
            Stages = stages;
            Parts = parts;
        }

        public IUniverseReader Universe { get; }
        public IStageStack Stages { get; }
        public IHudPartQuery Parts { get; }
    }
}

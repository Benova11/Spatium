using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>What the alert feed reads about vehicles when an event names one, as one dependency: the universe, the stage
    /// stack (which stage a part lights with) and the part query (engine condition, part names).</summary>
    public sealed class AlertVehicleSources
    {
        public AlertVehicleSources(IUniverseReader universe, IStageStack stages, IHudPartQuery parts, IEntryHudModel entry,
            Spatium.Core.Simulation.ISimulationCheckpoints restores)
        {
            Restores = restores;
            Entry = entry;
            Universe = universe;
            Stages = stages;
            Parts = parts;
        }

        public IUniverseReader Universe { get; }
        public IStageStack Stages { get; }
        public IHudPartQuery Parts { get; }

        /// <summary>The entry read model: in the entry column the q·α caution and the impact warning are not news (UX return-and-entry §9).</summary>
        public IEntryHudModel Entry { get; }

        /// <summary>Checkpoint restores: the feed starts again from the restored state (a sticky loss line included).</summary>
        public Spatium.Core.Simulation.ISimulationCheckpoints Restores { get; }
    }
}

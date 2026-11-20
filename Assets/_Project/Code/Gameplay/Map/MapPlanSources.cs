using Spatium.Core.Prediction;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Planning;
using Spatium.Services.Input;

namespace Spatium.Gameplay.Map
{
    /// <summary>What the map's plan layer reads, as one dependency: the planning read model, Core's sampler, the bodies and the planning keys.</summary>
    public sealed class MapPlanSources
    {
        public MapPlanSources(IPlanningReadModel planning, ITrajectorySampler sampler, ISolarSystem system, IPlanningInput keys, PlanningSettingsAsset settings)
        {
            Planning = planning;
            Sampler = sampler;
            System = system;
            Keys = keys;
            Settings = settings;
        }

        public IPlanningReadModel Planning { get; }
        public ITrajectorySampler Sampler { get; }
        public ISolarSystem System { get; }
        public IPlanningInput Keys { get; }
        public PlanningSettingsAsset Settings { get; }
    }
}

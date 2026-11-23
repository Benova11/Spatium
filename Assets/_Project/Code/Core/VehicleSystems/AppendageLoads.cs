using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>The reference <see cref="IAppendageLoads"/> (the rule is stated on the interface).</summary>
    public sealed class AppendageLoads : IAppendageLoads
    {
        readonly IPartCatalog _parts;
        readonly IPartLoss _loss;
        readonly ISystemEventLog _log;

        public AppendageLoads(IPartCatalog parts, IPartLoss loss, ISystemEventLog log)
        {
            _parts = parts;
            _loss = loss;
            _log = log;
        }

        public void Check(UniverseState universe, VehicleState vehicle, double time)
        {
            if (vehicle.Situation == Situation.Destroyed || vehicle.Parts.Count < 2)
            {
                return;
            }

            double sensed = vehicle.ProperAcceleration.Magnitude;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                var modules = _parts.Get(part.DefinitionId).Modules;
                for (int m = 0; m < modules.Count && m < part.Modules.Count; m++)
                {
                    if (modules[m] is IDeployableModule deployable && part.Modules[m] is DeployableModuleState state && sensed > deployable.LoadLimit
                        && !DeployableRule.IsStowed(deployable, state, time))
                    {
                        int id = part.InstanceId;
                        VehicleId owner = vehicle.Id;
                        _loss.Destroy(universe, vehicle, id, DestructionCause.AppendageOverload, time);
                        _log.Add(new VehicleSystemEvent(time, owner, VehicleSystemEventKind.AppendageLost, sensed, (int)AppendageFamilies.Of(deployable), id));
                        return;
                    }
                }
            }
        }
    }
}

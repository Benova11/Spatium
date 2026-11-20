using Spatium.Core.Propulsion;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>The reference <see cref="IStageBurnouts"/>.</summary>
    public sealed class StageBurnouts : IStageBurnouts
    {
        readonly IDesignVehicleBuilder _builder;
        readonly IStageStack _stack;
        readonly IVehicleTopology _topology;
        readonly IPropellantSource _propellant;
        readonly IPartCatalog _parts;

        public StageBurnouts(IDesignVehicleBuilder builder, IStageStack stack, IVehicleTopology topology, IPropellantSource propellant, IPartCatalog parts)
        {
            _builder = builder;
            _stack = stack;
            _topology = topology;
            _propellant = propellant;
            _parts = parts;
        }

        public VehicleState AtBurnout(DesignVehicle vehicle, StagePerformance performance, int stageIndex)
        {
            VehicleState state = _builder.Instantiate(vehicle);
            int n = state.Parts.Count;
            int[] section = (int[])_topology.Get(state).Section.Clone();
            var drops = new int[n];
            _stack.DropActivations(state, drops);

            for (int s = 0; s <= stageIndex && s < performance.Stages.Count; s++)
            {
                StageReadout stage = performance.Stages[s];
                if (!stage.IsPropulsive || s >= state.Stages.Count)
                {
                    continue;
                }

                int[] group = state.Stages[s];
                for (int i = 0; i < n; i++)
                {
                    PartState part = state.Parts[i];
                    if (!(drops[i] > s) || System.Array.IndexOf(group, part.InstanceId) < 0)
                    {
                        continue;
                    }

                    PartDefinition definition = _parts.Get(part.DefinitionId);
                    for (int m = 0; m < definition.Modules.Count; m++)
                    {
                        if (!(definition.Modules[m] is EngineModuleDefinition engine))
                        {
                            continue;
                        }

                        double limit = part.Modules[m] is EngineModuleState engineState ? engineState.ThrustLimit : 1;
                        double flow = EnginePerformance.MassFlow(engine, EnginePerformance.LimitedThrottle(engine, 1, limit));
                        for (int r = 0; r < engine.Propellants.Count; r++)
                        {
                            _propellant.Draw(state, section[i], engine.Propellants[r].Resource, flow * engine.Propellants[r].MassFraction * stage.BurnTime);
                        }
                    }
                }
            }

            var remaining = new VehicleState { Name = state.Name, Situation = Situation.Flying, Stages = state.Stages };
            for (int i = 0; i < n; i++)
            {
                if (drops[i] > stageIndex)
                {
                    remaining.Parts.Add(state.Parts[i]);
                }
            }

            return remaining;
        }
    }
}

using System.Collections.Generic;
using Spatium.Core.Simulation;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The one table of what a stage activation does per module kind: clamps release, engines ignite, decouplers fire, a parachute
    /// part asks for the next parachute set (one request per activation, acted on by <c>Recovery.ParachutePhase</c>).
    /// A module kind with no stage action is skipped. Decouplers fire last, so the stage's engines ignite on the
    /// whole vehicle first.
    /// </summary>
    public sealed class StagingService : IStagingService
    {
        readonly IPartCatalog _parts;
        readonly ISeparationService _separation;
        readonly IVehicleModuleQuery _modules;
        readonly ISimulationEventSink _events;

        public StagingService(IPartCatalog parts, ISeparationService separation, IVehicleModuleQuery modules, ISimulationEventSink events)
        {
            _parts = parts;
            _separation = separation;
            _modules = modules;
            _events = events;
        }

        public bool ActivateNextStage(UniverseState universe, VehicleState vehicle)
        {
            if (vehicle.CurrentStage >= vehicle.Stages.Count)
            {
                return false;
            }

            int[] group = vehicle.Stages[vehicle.CurrentStage];
            vehicle.CurrentStage++;
            var decouplers = new List<int>();
            bool parachutes = false;

            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                if (!Contains(group, part.InstanceId))
                {
                    continue;
                }

                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    IPartModuleDefinition module = definition.Modules[m];
                    if (module is LaunchClampModuleDefinition && part.Modules[m] is LaunchClampModuleState clamp)
                    {
                        clamp.Released = true;
                    }
                    else if (module is EngineModuleDefinition engineDefinition && part.Modules[m] is EngineModuleState engine)
                    {
                        Ignite(universe, vehicle, part, engineDefinition, engine);
                    }
                    else if (module is DecouplerModuleDefinition && part.Modules[m] is DecouplerModuleState decoupler && !decoupler.Fired)
                    {
                        decouplers.Add(part.InstanceId);
                    }
                    else if (module is ParachuteModuleDefinition)
                    {
                        parachutes = true;
                    }
                }
            }

            if (vehicle.Situation == Situation.Prelaunch && !_modules.IsClamped(vehicle.Parts))
            {
                vehicle.Situation = Situation.Flying;
                _events.Publish(new SituationChanged(universe.Time, vehicle.Id, Situation.Prelaunch, Situation.Flying));
            }

            if (parachutes)
            {
                vehicle.Recovery.PendingDeploys++;
            }

            for (int d = 0; d < decouplers.Count; d++)
            {
                FireDecoupler(universe, vehicle, decouplers[d]);
            }

            return true;
        }

        public bool IgniteAhead(UniverseState universe, VehicleState vehicle, int activation)
        {
            if (activation < vehicle.CurrentStage || activation >= vehicle.Stages.Count)
            {
                return false;
            }

            int[] group = vehicle.Stages[activation];
            bool lit = false;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                if (!Contains(group, part.InstanceId))
                {
                    continue;
                }

                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is EngineModuleDefinition engineDefinition && part.Modules[m] is EngineModuleState engine)
                    {
                        Ignite(universe, vehicle, part, engineDefinition, engine);
                        lit |= engine.Ignited;
                    }
                }
            }

            return lit;
        }

        void Ignite(UniverseState universe, VehicleState vehicle, PartState part, EngineModuleDefinition definition, EngineModuleState engine)
        {
            if (engine.Ignited)
            {
                return;
            }

            if (!definition.AllowsIgnition(engine.Ignitions))
            {
                return;
            }

            engine.Ignited = true;
            engine.FlamedOut = false;
            engine.Ignitions++;
            _events.Publish(new EngineStateChanged(universe.Time, vehicle.Id, part.InstanceId, EngineEvent.Ignited));
        }

        /// <summary>Fires the decoupler wherever it is now (an earlier separation in this stage may have moved it).</summary>
        void FireDecoupler(UniverseState universe, VehicleState vehicle, int decouplerId)
        {
            VehicleState owner = vehicle;
            int index = owner.IndexOfPart(decouplerId);
            for (int v = universe.Vehicles.Count - 1; index < 0 && v >= 0; v--)
            {
                owner = universe.Vehicles[v];
                index = owner.IndexOfPart(decouplerId);
            }

            if (index < 0)
            {
                return;
            }

            PartState part = owner.Parts[index];
            PartDefinition definition = _parts.Get(part.DefinitionId);
            for (int m = 0; m < definition.Modules.Count; m++)
            {
                if (!(definition.Modules[m] is DecouplerModuleDefinition decouplerDefinition) || !(part.Modules[m] is DecouplerModuleState state) || state.Fired)
                {
                    continue;
                }

                state.Fired = true;
                if (decouplerDefinition.StaysWith == DecouplerSide.Child)
                {
                    if (part.ParentInstanceId >= 0)
                    {
                        _separation.Separate(universe, owner, part.InstanceId, decouplerDefinition.EjectionImpulse);
                    }
                }
                else
                {
                    // Cut every child connection. Collect first: each separation rebuilds the part lists.
                    var children = new List<int>();
                    for (int i = 0; i < owner.Parts.Count; i++)
                    {
                        if (owner.Parts[i].ParentInstanceId == part.InstanceId)
                        {
                            children.Add(owner.Parts[i].InstanceId);
                        }
                    }

                    for (int c = 0; c < children.Count; c++)
                    {
                        VehicleState current = owner.IndexOfPart(part.InstanceId) >= 0 ? owner : FindOwner(universe, part.InstanceId);
                        _separation.Separate(universe, current, children[c], decouplerDefinition.EjectionImpulse);
                    }
                }

                owner.InvalidatePartSet();
            }
        }

        static VehicleState FindOwner(UniverseState universe, int partInstanceId)
        {
            for (int v = universe.Vehicles.Count - 1; v >= 0; v--)
            {
                if (universe.Vehicles[v].IndexOfPart(partInstanceId) >= 0)
                {
                    return universe.Vehicles[v];
                }
            }

            return null;
        }

        static bool Contains(int[] ids, int id)
        {
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i] == id)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

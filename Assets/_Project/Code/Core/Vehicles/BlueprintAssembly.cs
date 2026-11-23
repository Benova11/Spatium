using System;
using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The one home of turning a blueprint into a vehicle's parts and stages (pure functions): parts ordered parents first
    /// (breadth first, blueprint order among siblings), module states created by their definitions, the blueprint part's
    /// settings applied (tank fills, engine thrust limits), the stage list copied. The factory uses it for vehicles it adds to
    /// the universe; the assembly screen for vehicles it only analyses.
    /// </summary>
    public static class BlueprintAssembly
    {
        /// <summary>
        /// A new detached <see cref="VehicleState"/> (no id, not in any universe, at the origin, identity attitude,
        /// <see cref="Situation.Prelaunch"/>) holding <paramref name="blueprint"/>'s parts and stages. Throws if the blueprint is
        /// not a single tree or names an unknown part.
        /// </summary>
        public static VehicleState Build(VehicleBlueprint blueprint, IPartCatalog parts)
        {
            if (blueprint == null) throw new ArgumentNullException(nameof(blueprint));
            List<PartPlacement> ordered = OrderParentsFirst(blueprint.Parts);
            var vehicle = new VehicleState { Name = blueprint.Name, Situation = Situation.Prelaunch, AscentStageLimit = blueprint.AscentStageLimit };
            for (int i = 0; i < ordered.Count; i++)
            {
                PartPlacement p = ordered[i];
                PartDefinition definition = parts.Get(p.PartId);
                var part = new PartState
                {
                    InstanceId = p.InstanceId,
                    DefinitionId = p.PartId,
                    ParentInstanceId = p.ParentInstanceId,
                    AttachNodeId = p.AttachNodeId,
                    ParentAttachNodeId = p.ParentAttachNodeId,
                    Position = p.Position,
                    Rotation = p.Rotation.Normalized,
                };
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    IPartModuleState state = definition.Modules[m].CreateState();
                    Apply(definition.Modules[m], state, p.Settings);
                    part.Modules.Add(state);
                }

                vehicle.Parts.Add(part);
            }

            if (blueprint.Stages != null)
            {
                for (int s = 0; s < blueprint.Stages.Count; s++)
                {
                    IReadOnlyList<int> ids = blueprint.Stages[s].PartInstanceIds;
                    var copy = new int[ids.Count];
                    for (int k = 0; k < copy.Length; k++)
                    {
                        copy[k] = ids[k];
                    }

                    vehicle.Stages.Add(copy);
                    vehicle.StageRoles.Add(blueprint.Stages[s].Role);
                }
            }

            return vehicle;
        }

        /// <summary>Applies the part's assembly settings to one fresh module state (tanks: fill; engines: thrust limit).</summary>
        static void Apply(IPartModuleDefinition definition, IPartModuleState state, PartSettings settings)
        {
            if (definition is TankModuleDefinition tank && state is TankModuleState tankState)
            {
                double fill = settings.FillOf(tank.Resource);
                // NaN fails both comparisons: test the valid range, so a non-finite fill loads the tank full.
                tankState.Amount = tank.Capacity * (fill >= 0 && fill <= 1 ? fill : fill < 0 ? 0 : 1);
            }
            else if (state is EngineModuleState engine)
            {
                engine.ThrustLimit = settings.ThrustLimit;
            }
        }

        static List<PartPlacement> OrderParentsFirst(IReadOnlyList<PartPlacement> parts)
        {
            if (parts == null || parts.Count == 0) throw new ArgumentException("A blueprint needs parts.", nameof(parts));
            var ordered = new List<PartPlacement>(parts.Count);
            var placed = new HashSet<int>();
            int roots = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].ParentInstanceId < 0)
                {
                    roots++;
                    ordered.Add(parts[i]);
                    placed.Add(parts[i].InstanceId);
                }
            }

            if (roots != 1) throw new ArgumentException($"A blueprint has exactly one root part (found {roots}).", nameof(parts));
            // Breadth first, blueprint order among siblings (deterministic).
            var children = new Dictionary<int, List<PartPlacement>>();
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].ParentInstanceId >= 0)
                {
                    if (!children.TryGetValue(parts[i].ParentInstanceId, out List<PartPlacement> list))
                    {
                        children[parts[i].ParentInstanceId] = list = new List<PartPlacement>();
                    }

                    list.Add(parts[i]);
                }
            }

            for (int head = 0; head < ordered.Count; head++)
            {
                if (!children.TryGetValue(ordered[head].InstanceId, out List<PartPlacement> list))
                {
                    continue;
                }

                for (int i = 0; i < list.Count; i++)
                {
                    if (!placed.Add(list[i].InstanceId))
                    {
                        throw new ArgumentException($"Duplicate part instance id {list[i].InstanceId}.", nameof(parts));
                    }

                    ordered.Add(list[i]);
                }
            }

            if (ordered.Count != parts.Count)
            {
                throw new ArgumentException("Every blueprint part must hang from the root (found detached parts or duplicates).", nameof(parts));
            }

            return ordered;
        }
    }
}

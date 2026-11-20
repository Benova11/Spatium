using System;
using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Simulation;

namespace Spatium.Core.Vehicles
{
    /// <summary>Builds <see cref="VehicleState"/>s from blueprints (parts ordered parents first, module states from their definitions).</summary>
    public sealed class VehicleFactory : IVehicleFactory
    {
        readonly UniverseState _universe;
        readonly IPartCatalog _parts;
        readonly IMassProperties _mass;
        readonly ISimulationEventSink _events;

        public VehicleFactory(UniverseState universe, IPartCatalog parts, IMassProperties mass, ISimulationEventSink events)
        {
            _universe = universe;
            _parts = parts;
            _mass = mass;
            _events = events;
        }

        public VehicleState Create(VehicleBlueprint blueprint, in VehiclePlacement placement)
        {
            if (blueprint == null) throw new ArgumentNullException(nameof(blueprint));
            List<PartPlacement> ordered = OrderParentsFirst(blueprint.Parts);

            var vehicle = new VehicleState
            {
                Name = blueprint.Name,
                ReferenceBody = placement.ReferenceBody,
                Attitude = placement.Attitude.Normalized,
                AngularVelocity = placement.AngularVelocity,
                Situation = placement.Situation,
            };

            for (int i = 0; i < ordered.Count; i++)
            {
                PartPlacement p = ordered[i];
                PartDefinition definition = _parts.Get(p.PartId);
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
                    part.Modules.Add(definition.Modules[m].CreateState());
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
                }
            }

            // The placement gives the vehicle-frame origin; the state is the centre of mass.
            Vector3d com = _mass.Get(vehicle).CentreOfMass;
            Vector3d comOffset = vehicle.Attitude.Rotate(com);
            Vector3d omegaInertial = vehicle.Attitude.Rotate(placement.AngularVelocity);
            vehicle.Position = placement.State.Position + comOffset;
            vehicle.Velocity = placement.State.Velocity + Vector3d.Cross(omegaInertial, comOffset);
            vehicle.PreviousReferencePosition = placement.State.Position;
            vehicle.PreviousAttitude = vehicle.Attitude;

            vehicle.Id = _universe.AllocateVehicleId();
            _universe.Vehicles.Add(vehicle);
            if (_universe.ActiveVehicleId.IsNone)
            {
                _universe.ActiveVehicleId = vehicle.Id;
            }

            _events.Publish(new VehicleCreated(_universe.Time, vehicle.Id, VehicleId.None));
            return vehicle;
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

            // Breadth-first by repeated passes keeps blueprint order among siblings (deterministic).
            for (int head = 0; head < ordered.Count; head++)
            {
                int parentId = ordered[head].InstanceId;
                for (int i = 0; i < parts.Count; i++)
                {
                    if (parts[i].ParentInstanceId == parentId)
                    {
                        if (!placed.Add(parts[i].InstanceId))
                        {
                            throw new ArgumentException($"Duplicate part instance id {parts[i].InstanceId}.", nameof(parts));
                        }

                        ordered.Add(parts[i]);
                    }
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

using System;
using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Simulation;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Splits a rigid vehicle in two. Each half inherits the rigid body's motion at its own centre of mass
    /// (v + ω × d, same ω), which conserves total linear and angular momentum exactly; the ejection impulse is then
    /// applied equal and opposite at the connection point, which conserves both again. A structural break is the same split
    /// with no impulse, and each piece's stage list pruned to its own parts. Rare event: allocation is fine.
    /// </summary>
    public sealed class SeparationService : ISeparationService
    {
        readonly IPartCatalog _parts;
        readonly IMassProperties _mass;
        readonly IVehicleTopology _topology;
        readonly ISimulationEventSink _events;

        public SeparationService(IPartCatalog parts, IMassProperties mass, IVehicleTopology topology, ISimulationEventSink events)
        {
            _parts = parts;
            _mass = mass;
            _topology = topology;
            _events = events;
        }

        public VehicleState Separate(UniverseState universe, VehicleState vehicle, int childPartInstanceId, double ejectionImpulse)
        {
            VehicleState other = Split(universe, vehicle, childPartInstanceId, ejectionImpulse);
            _events.Publish(new VehicleCreated(universe.Time, other.Id, vehicle.Id));
            _events.Publish(new StageSeparated(universe.Time, vehicle.Id, other.Id, childPartInstanceId));
            return other;
        }

        public VehicleState Break(UniverseState universe, VehicleState vehicle, int childPartInstanceId)
        {
            VehicleState other = Split(universe, vehicle, childPartInstanceId, 0);
            KeepOwnStages(vehicle);
            KeepOwnStages(other);
            _events.Publish(new VehicleCreated(universe.Time, other.Id, vehicle.Id));
            return other;
        }

        /// <summary>
        /// Prunes the stage list to the piece's own parts: each activation keeps the ids it still has, empty ones go, and
        /// the current stage index counts the activations kept before it.
        /// </summary>
        static void KeepOwnStages(VehicleState piece)
        {
            var stages = new List<int[]>();
            int current = 0;
            for (int s = 0; s < piece.Stages.Count; s++)
            {
                int[] group = piece.Stages[s];
                var own = new List<int>();
                for (int k = 0; k < group.Length; k++)
                {
                    if (piece.IndexOfPart(group[k]) >= 0)
                    {
                        own.Add(group[k]);
                    }
                }

                if (own.Count == 0)
                {
                    continue;
                }

                stages.Add(own.ToArray());
                if (s < piece.CurrentStage)
                {
                    current++;
                }
            }

            piece.Stages = stages;
            piece.CurrentStage = current;
        }

        /// <summary>The split itself: both halves keep the rigid motion, then the impulse; the new half joins the universe.</summary>
        VehicleState Split(UniverseState universe, VehicleState vehicle, int childPartInstanceId, double ejectionImpulse)
        {
            int child = vehicle.IndexOfPart(childPartInstanceId);
            if (child < 0) throw new ArgumentException($"{vehicle.Id} has no part {childPartInstanceId}.", nameof(childPartInstanceId));
            VehicleTopologyCache topology = _topology.Get(vehicle);
            int parent = topology.ParentIndex[child];
            if (parent < 0) throw new ArgumentException("The root part has no connection to cut.", nameof(childPartInstanceId));

            MassProperties before = _mass.Get(vehicle);
            List<PartState> parts = vehicle.Parts;
            PartState childPart = parts[child];
            ConnectionGeometry(parts[parent], childPart, out Vector3d point, out Vector3d axis);

            // Descendants follow their ancestors in the list, so one forward pass marks the child's subtree.
            int n = parts.Count;
            var inSubtree = new bool[n];
            inSubtree[child] = true;
            for (int i = child + 1; i < n; i++)
            {
                int p = topology.ParentIndex[i];
                inSubtree[i] = p >= 0 && inSubtree[p];
            }

            bool subtreeKeepsId = HighestPriority(parts, inSubtree, true) > HighestPriority(parts, inSubtree, false);
            var kept = new List<PartState>();
            var split = new List<PartState>();
            for (int i = 0; i < n; i++)
            {
                (inSubtree[i] == subtreeKeepsId ? kept : split).Add(parts[i]);
            }

            childPart.ParentInstanceId = -1;
            childPart.AttachNodeId = null;
            childPart.ParentAttachNodeId = null;

            Vector3d r = vehicle.Position;
            Vector3d v = vehicle.Velocity;
            QuaternionD attitude = vehicle.Attitude;
            Vector3d omega = vehicle.AngularVelocity;

            var other = new VehicleState
            {
                Id = universe.AllocateVehicleId(),
                Name = vehicle.Name + " debris",
                ReferenceBody = vehicle.ReferenceBody,
                Attitude = attitude,
                Situation = vehicle.Situation,
                Parts = split,
                Stages = new List<int[]>(vehicle.Stages),
                CurrentStage = vehicle.CurrentStage,
            };
            // One stage counter: the piece keeps the consumed request count, so a controller never replays old requests on
            // it. Its other commands start fresh (no controller yet: throttle 0, so its engines shut down).
            other.Commands.LastStageRequestCount = vehicle.Commands.LastStageRequestCount;
            vehicle.Parts = kept;
            vehicle.InvalidatePartSet();

            Inherit(vehicle, r, v, omega, before.CentreOfMass);
            Inherit(other, r, v, omega, before.CentreOfMass);

            // The axis points from the parent side toward the child side; the child side is pushed along it.
            VehicleState childSide = subtreeKeepsId ? vehicle : other;
            VehicleState parentSide = subtreeKeepsId ? other : vehicle;
            ApplyImpulse(childSide, point, axis * ejectionImpulse);
            ApplyImpulse(parentSide, point, axis * -ejectionImpulse);

            vehicle.PreviousReferencePosition = vehicle.ReferencePositionFor(_mass.Get(vehicle));
            other.PreviousReferencePosition = other.ReferencePositionFor(_mass.Get(other));
            other.PreviousAttitude = attitude;

            universe.Vehicles.Add(other);
            return other;
        }

        void Inherit(VehicleState piece, Vector3d r, Vector3d v, Vector3d omega, Vector3d wholeCentreOfMass)
        {
            Vector3d d = _mass.Get(piece).CentreOfMass - wholeCentreOfMass;
            piece.Position = r + piece.Attitude.Rotate(d);
            piece.Velocity = v + piece.Attitude.Rotate(Vector3d.Cross(omega, d));
            piece.AngularVelocity = omega;
        }

        /// <summary>Applies an impulse (vehicle-frame vector, N·s) at a vehicle-frame point.</summary>
        void ApplyImpulse(VehicleState piece, Vector3d point, Vector3d impulse)
        {
            MassProperties mp = _mass.Get(piece);
            piece.Velocity += piece.Attitude.Rotate(impulse) / mp.Mass;
            piece.AngularVelocity += mp.Inertia.Inverse * Vector3d.Cross(point - mp.CentreOfMass, impulse);
        }

        void ConnectionGeometry(PartState parent, PartState child, out Vector3d point, out Vector3d axis)
        {
            PartDefinition parentDefinition = _parts.Get(parent.DefinitionId);
            if (parentDefinition.TryGetAttachNode(child.ParentAttachNodeId, out AttachNodeDefinition node))
            {
                point = parent.Position + parent.Rotation.Rotate(node.Position);
                axis = parent.Rotation.Rotate(node.Direction).Normalized;
                return;
            }

            point = (parent.Position + child.Position) * 0.5;
            axis = (child.Position - parent.Position).Normalized;
            if (axis.SqrMagnitude == 0)
            {
                axis = Vector3d.UnitZ;
            }
        }

        int HighestPriority(List<PartState> parts, bool[] inSubtree, bool subtree)
        {
            int best = int.MinValue;
            for (int i = 0; i < parts.Count; i++)
            {
                if (inSubtree[i] != subtree)
                {
                    continue;
                }

                PartDefinition definition = _parts.Get(parts[i].DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is CommandModuleDefinition command && command.ControlPriority > best)
                    {
                        best = command.ControlPriority;
                    }
                }
            }

            return best;
        }
    }
}

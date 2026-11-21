using System;
using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Structure;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Splits a rigid vehicle in two. Each half inherits the rigid body's motion at its own centre of mass
    /// (v + ω × d, same ω), which conserves total linear and angular momentum exactly; the ejection impulse is then
    /// applied equal and opposite at the connection point (<see cref="ConnectionGeometry"/>: the separating child's own
    /// node), pushing the child out along its node's outward direction — away from what it was attached to — which
    /// conserves both again. A structural break is the same split
    /// with no impulse, and each piece's stage list pruned to its own parts.
    /// <para>A held vehicle (<see cref="IVehicleHold"/>: on the pad, landed) stays held only in the piece that still
    /// carries its support (<see cref="IVehicleSupport"/>, the rule the structural model loads: the clamping parts, else the
    /// parts in ground contact, judged on the whole vehicle before the split). A held piece keeps the vehicle's
    /// <see cref="SurfaceAnchor"/>; every other piece becomes <see cref="Situation.Flying"/> with
    /// <see cref="SurfaceAnchor.None"/> (raising <see cref="SituationChanged"/> for the piece that keeps the id), so nothing
    /// is left pinned in mid-air on a support it no longer has.</para>
    /// Rare event: allocation is fine.
    /// </summary>
    public sealed class SeparationService : ISeparationService
    {
        readonly IPartCatalog _parts;
        readonly IMassProperties _mass;
        readonly IVehicleTopology _topology;
        readonly ISimulationEventSink _events;
        readonly IVehicleHold _hold;
        readonly IVehicleSupport _support;
        readonly IStatePointRecentring _recentring;

        public SeparationService(
            IPartCatalog parts,
            IMassProperties mass,
            IVehicleTopology topology,
            ISimulationEventSink events,
            IVehicleHold hold,
            IVehicleSupport support,
            IStatePointRecentring recentring)
        {
            _parts = parts;
            _mass = mass;
            _topology = topology;
            _events = events;
            _hold = hold;
            _support = support;
            _recentring = recentring;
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
            vehicle.StructuralBreaks++;
            other.StructuralBreaks = vehicle.StructuralBreaks;
            _events.Publish(new VehicleCreated(universe.Time, other.Id, vehicle.Id));
            return other;
        }

        /// <summary>
        /// Prunes the stage list to the piece's own parts: each activation keeps the ids it still has, empty ones go, and
        /// the current stage index counts the activations kept before it; the payload marker moves to the last kept activation
        /// at or before it (<see cref="VehicleBlueprint.NoAscentStages"/> when none is).
        /// </summary>
        static void KeepOwnStages(VehicleState piece)
        {
            var stages = new List<int[]>();
            var roles = new List<string>();
            int current = 0;
            bool limited = piece.AscentStageLimit != VehicleBlueprint.AllStages;
            int limit = limited ? VehicleBlueprint.NoAscentStages : VehicleBlueprint.AllStages;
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
                roles.Add(s < piece.StageRoles.Count ? piece.StageRoles[s] : null);
                if (limited && s <= piece.AscentStageLimit)
                {
                    limit = stages.Count - 1;
                }

                if (s < piece.CurrentStage)
                {
                    current++;
                }
            }

            piece.Stages = stages;
            piece.StageRoles = roles;
            piece.CurrentStage = current;
            piece.AscentStageLimit = limit;
            // The activations were renumbered: an armed confirm or a pair's owed ignition no longer names the right one.
            piece.Staging.ClearPending();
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
            ConnectionGeometry.Of(childPart, _parts.Get(childPart.DefinitionId), parts[parent], out Vector3d point, out Vector3d axis);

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
            bool held = _hold.IsHeld(vehicle);
            bool keptSupported = false, splitSupported = false;
            if (held)
            {
                var supported = new bool[n];
                _support.MarkSupported(vehicle, supported);
                for (int i = 0; i < n; i++)
                {
                    keptSupported |= supported[i] && inSubtree[i] == subtreeKeepsId;
                    splitSupported |= supported[i] && inSubtree[i] != subtreeKeepsId;
                }
            }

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
                StageRoles = new List<string>(vehicle.StageRoles),
                CurrentStage = vehicle.CurrentStage,
                AscentStageLimit = vehicle.AscentStageLimit,
                SensedDeltaV = vehicle.SensedDeltaV,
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
            if (held)
            {
                KeepHoldWhereSupported(universe, vehicle, other, keptSupported, splitSupported);
            }

            return other;
        }

        /// <summary>The pieces of a held vehicle: each stays held only if it carries the support (see the class remarks); the other flies free.</summary>
        void KeepHoldWhereSupported(UniverseState universe, VehicleState vehicle, VehicleState other, bool vehicleSupported, bool otherSupported)
        {
            if (otherSupported)
            {
                other.SurfaceAnchor = vehicle.SurfaceAnchor;
            }
            else
            {
                other.Situation = Situation.Flying;
                other.SurfaceAnchor = SurfaceAnchor.None;
            }

            if (!vehicleSupported)
            {
                Situation from = vehicle.Situation;
                vehicle.Situation = Situation.Flying;
                vehicle.SurfaceAnchor = SurfaceAnchor.None;
                _events.Publish(new SituationChanged(universe.Time, vehicle.Id, from, Situation.Flying));
            }
        }

        /// <summary>The piece starts as the whole vehicle's state point, then follows its own centre of mass (v + R(ω × d)).</summary>
        void Inherit(VehicleState piece, Vector3d r, Vector3d v, Vector3d omega, Vector3d wholeCentreOfMass)
        {
            piece.Position = r;
            piece.Velocity = v;
            piece.AngularVelocity = omega;
            _recentring.Recentre(piece, wholeCentreOfMass);
        }

        /// <summary>Applies an impulse (vehicle-frame vector, N·s) at a vehicle-frame point.</summary>
        void ApplyImpulse(VehicleState piece, Vector3d point, Vector3d impulse)
        {
            MassProperties mp = _mass.Get(piece);
            Vector3d kick = piece.Attitude.Rotate(impulse) / mp.Mass;
            piece.Velocity += kick;
            // The ejection is a non-gravitational impulse: the piece's accelerometers sense it (S4 review nit).
            piece.SensedDeltaV += kick;
            piece.AngularVelocity += mp.Inertia.Inverse * Vector3d.Cross(point - mp.CentreOfMass, impulse);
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

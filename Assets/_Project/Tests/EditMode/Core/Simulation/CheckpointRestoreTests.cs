using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Simulation
{
    /// <summary>
    /// What a checkpoint restore must rewind besides the state (S5 T9, review C1/C2/C10): services' derived caches keyed on counters the
    /// restore rewinds (a different plan edit at the same revision after a restore flies as a fresh run of that timeline), the checkpoint
    /// phase's own memory (a restored touchdown is not taken again; a second vehicle's launch gets its own checkpoint), and every field of
    /// every state type is one the copier copies (nothing aliased between a checkpoint and the live state).
    /// </summary>
    public sealed class CheckpointRestoreTests
    {
        const double Leo = 200e3;

        [Test]
        public void A_different_plan_edit_at_the_same_revision_after_a_restore_flies_as_a_fresh_run()
        {
            // Timeline B, flown fresh: the node moved to +120 s and burnt by hand at its ignition window.
            TestSimulation fresh = Prepared(out VehicleState freshVehicle, out int freshNode);
            fresh.PlanEditor.Move(freshVehicle.Id, freshNode, fresh.Universe.Time + 120.0);
            FlyByHand(fresh, freshVehicle);
            NodeBurnRecord expected = freshVehicle.BurnRecord;
            Assert.That(expected.IsSet && expected.NodeId == freshNode, Is.True, "the hand-flown burn is credited to the node in the fresh run");

            // Timeline A then B: the same checkpoint, a far move (cached at revision R + 1 while thrusting), restore, the B move (R + 1 again).
            TestSimulation sim = Prepared(out VehicleState vehicle, out int node);
            sim.Checkpoints.Take(CheckpointKind.BeforeBurn, vehicle.ReferenceBody, node);
            int revision = vehicle.FlightPlan.Revision;
            sim.PlanEditor.Move(vehicle.Id, node, sim.Universe.Time + 3000.0);
            sim.Input(vehicle, 1, AttitudeMode.StabilityAssist, Vector3d.UnitZ, 1);
            sim.Steps(5);
            Assert.That(sim.Checkpoints.Restore(sim.Checkpoints.Checkpoints.Count - 1), Is.True);
            vehicle = sim.Universe.Vehicles[0];
            sim.PlanEditor.Move(vehicle.Id, node, sim.Universe.Time + 120.0);
            Assert.That(vehicle.FlightPlan.Revision, Is.EqualTo(revision + 1), "the B edit reuses the A edit's revision (the cache's key)");
            FlyByHand(sim, vehicle);

            Assert.That(vehicle.BurnRecord.NodeId, Is.EqualTo(expected.NodeId));
            Assert.That(vehicle.BurnRecord.StartTime, Is.EqualTo(expected.StartTime), "the record opened at the fresh run's step");
            Assert.That(vehicle.BurnRecord.CreditUntil, Is.EqualTo(expected.CreditUntil), "the credit window of the B node, not the abandoned A node");
            Assert.That(StateHash.Of(sim.Universe), Is.EqualTo(StateHash.Of(fresh.Universe)), "bit-identical to the fresh run");
            Assert.That(sim.Checkpoints.RestoreCount, Is.EqualTo(1));
        }

        [Test]
        public void Restoring_a_touchdown_checkpoint_does_not_take_it_again()
        {
            TestSimulation sim = TestSimulation.EarthWithoutAir();
            var phase = new CheckpointPhase(sim.Checkpoints, sim.Catalog);
            VehicleState lander = sim.Factory.Create(TestParts.SingleStage(), new VehiclePlacement(TestBodies.Moon,
                new StateVector(new Vector3d(TestBodies.MoonRadius + 10, 0, 0), Vector3d.Zero), QuaternionD.Identity, Vector3d.Zero, Situation.Flying));
            sim.Universe.ActiveVehicleId = lander.Id;
            phase.Step(sim.Universe, new StepContext(0, 0.02, 1));
            lander.Situation = Situation.Landed;
            phase.Step(sim.Universe, new StepContext(0.02, 0.02, 2));
            Assert.That(Count(sim, CheckpointKind.Touchdown), Is.EqualTo(1), "down on an airless body: checkpointed");

            Assert.That(sim.Checkpoints.Restore(sim.Checkpoints.Checkpoints.Count - 1), Is.True);
            phase.Step(sim.Universe, new StepContext(0.02, 0.02, 2));
            phase.Step(sim.Universe, new StepContext(0.04, 0.02, 3));
            Assert.That(Count(sim, CheckpointKind.Touchdown), Is.EqualTo(1), "the restored touchdown is not taken again");
        }

        [Test]
        public void A_second_launch_gets_its_own_launch_checkpoint()
        {
            TestSimulation sim = TestSimulation.Earth();
            var phase = new CheckpointPhase(sim.Checkpoints, sim.Catalog);
            VehicleState first = sim.SpawnOnPad(TestParts.SingleStage(), TestVehicles.Cape);
            sim.Universe.ActiveVehicleId = first.Id;
            first.Program.Active = FlightProgramId.Ascent;
            phase.Step(sim.Universe, new StepContext(0, 0.02, 1));
            phase.Step(sim.Universe, new StepContext(0.02, 0.02, 2));
            Assert.That(Count(sim, CheckpointKind.Launch), Is.EqualTo(1));

            VehicleState second = sim.SpawnOnPad(TestParts.SingleStage(), TestVehicles.Cape);
            sim.Universe.ActiveVehicleId = second.Id;
            second.Program.Active = FlightProgramId.Ascent;
            sim.Universe.Restore(100.0, 0, 0);
            phase.Step(sim.Universe, new StepContext(100.0, 0.02, 3));
            Assert.That(sim.Checkpoints.Checkpoints[0].Kind, Is.EqualTo(CheckpointKind.Launch));
            Assert.That(sim.Checkpoints.Checkpoints[0].Time, Is.EqualTo(100.0), "the second vehicle's launch replaced the first's");
        }

        /// <summary>
        /// Every field of every type reachable from the checkpointed roots (declared types, and every concrete Core type assignable to a
        /// declared interface or abstract base) is a kind the copier copies: an unsupported field type fails here rather than alias a checkpoint.
        /// </summary>
        [Test]
        public void Every_field_reachable_from_the_state_is_one_the_copier_copies()
        {
            var copier = new StateCopier();
            Type[] core = typeof(UniverseState).Assembly.GetTypes();
            var seen = new HashSet<Type>();
            var pending = new Queue<Type>(new[] { typeof(UniverseState), typeof(ControlInputBuffer) });
            var unsupported = new List<string>();
            while (pending.Count > 0)
            {
                Type type = pending.Dequeue();
                if (!seen.Add(type))
                {
                    continue;
                }

                foreach (FieldInfo field in copier.FieldsOf(type))
                {
                    foreach (Type reached in Reached(field.FieldType, core))
                    {
                        StateCopier.CopyKind kind = copier.KindOf(reached);
                        if (kind == StateCopier.CopyKind.Unsupported)
                        {
                            unsupported.Add($"{type.Name}.{field.Name}: {reached}");
                        }
                        else if (kind == StateCopier.CopyKind.Object || kind == StateCopier.CopyKind.Struct)
                        {
                            pending.Enqueue(reached);
                        }
                    }
                }
            }

            Assert.That(unsupported, Is.Empty, "state fields the copier would alias or refuse");
            Assert.That(seen.Count, Is.GreaterThan(20), "the walk reached the vehicle state, not just the roots");
        }

        /// <summary>The concrete types a field of <paramref name="declared"/> may hold: element and type arguments unwrapped, interfaces and abstract bases expanded to Core's implementations.</summary>
        static IEnumerable<Type> Reached(Type declared, Type[] core)
        {
            if (declared.IsArray)
            {
                yield return declared;
                foreach (Type t in Reached(declared.GetElementType(), core)) yield return t;
                yield break;
            }

            if (declared.IsGenericType && (declared.GetGenericTypeDefinition() == typeof(List<>) || declared.GetGenericTypeDefinition() == typeof(Dictionary<,>)))
            {
                yield return declared;
                foreach (Type argument in declared.GetGenericArguments())
                foreach (Type t in Reached(argument, core))
                    yield return t;
                yield break;
            }

            if (declared.IsInterface || declared.IsAbstract)
            {
                foreach (Type t in core)
                {
                    if (!t.IsAbstract && !t.IsInterface && declared.IsAssignableFrom(t) && !t.IsGenericTypeDefinition && IsStateType(t))
                    {
                        yield return t;
                    }
                }

                yield break;
            }

            yield return declared;
        }

        /// <summary>A Core type that state holds (module states and the like), not a service that merely implements a read interface.</summary>
        static bool IsStateType(Type type) => !type.Name.EndsWith("Definition", StringComparison.Ordinal);

        static TestSimulation Prepared(out VehicleState vehicle, out int node)
        {
            TestSimulation sim = TestSimulation.EarthWithoutAir();
            double mu = TestBodies.EarthMu, r = TestBodies.EarthRadius + Leo;
            vehicle = sim.Spawn(TestParts.SingleStage(), new Vector3d(r, 0, 0), new Vector3d(0, System.Math.Sqrt(mu / r), 0), QuaternionD.Identity,
                Situation.Flying);
            sim.Universe.ActiveVehicleId = vehicle.Id;
            sim.Input(vehicle, 0, AttitudeMode.StabilityAssist, Vector3d.UnitZ, 1);
            sim.Steps(1);
            node = sim.PlanEditor.Add(vehicle.Id, sim.Universe.Time + 600.0).NodeId;
            sim.PlanEditor.SetComponents(vehicle.Id, node, 20.0, 0, 0);
            return sim;
        }

        /// <summary>Coasts to the node's window and burns 10 s by hand (no program: the recorder's hand-flown path), then coasts 30 s.</summary>
        static void FlyByHand(TestSimulation sim, VehicleState vehicle)
        {
            sim.Input(vehicle, 0, AttitudeMode.StabilityAssist, Vector3d.UnitZ, 1);
            sim.Steps(5500); // 110 s: inside the window of a node 120 s ahead
            sim.Input(vehicle, 1, AttitudeMode.StabilityAssist, Vector3d.UnitZ, 1);
            sim.Steps(500);
            sim.Input(vehicle, 0, AttitudeMode.StabilityAssist, Vector3d.UnitZ, 1);
            sim.Steps(1500);
        }

        static int Count(TestSimulation sim, CheckpointKind kind)
        {
            int count = 0;
            foreach (Checkpoint checkpoint in sim.Checkpoints.Checkpoints)
            {
                count += checkpoint.Kind == kind ? 1 : 0;
            }

            return count;
        }
    }
}

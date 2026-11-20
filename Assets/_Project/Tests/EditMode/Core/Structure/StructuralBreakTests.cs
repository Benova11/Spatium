using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Atmosphere;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;
using static Spatium.Tests.EditMode.Core.Structure.StructureTestStack;

namespace Spatium.Tests.EditMode.Core.Structure
{
    /// <summary>Break-up: a connection past its limit splits the vehicle once, conserving momentum, deterministically.</summary>
    public sealed class StructuralBreakTests
    {
        const double Thrust = 60000;

        /// <summary>The c2–c3 joint's compression under <see cref="Thrust"/> at the bottom: (m1 + m2)·F/M.</summary>
        static double JointLoad => (Masses[0] + Masses[1]) * Thrust / TotalMass;

        /// <summary>The stack with its bottom joint's compression limit at load / <paramref name="utilisation"/>, thrust applied, one structure step run.</summary>
        static TestSimulation BreakStep(double utilisation, out VehicleState vehicle, out StepContext step)
        {
            TestSimulation sim = NewSim(new StructuralLimits(JointLoad / utilisation, 1e12, 1e12, 1e12, 1e12));
            vehicle = Spawn(sim, Situation.Flying);
            vehicle.CurrentStage = 1;
            step = Step(sim);
            Push(vehicle, in step, 2, new Vector3d(0, 0, Thrust), new Vector3d(0, 0, Centres[2] - 0.5 * Length), new Vector3d(0, 0, CentreOfMass));
            new StructurePhase(sim.StructuralModel, sim.Separation, sim.Mass, sim.Events).Step(sim.Universe, in step);
            return sim;
        }

        [Test]
        public void A_joint_at_101_percent_breaks_once_on_its_governing_component_and_each_piece_keeps_its_own_stages_and_forces()
        {
            TestSimulation sim = BreakStep(1.01, out VehicleState vehicle, out StepContext step);

            Assert.That(sim.Events.Broken.Count, Is.EqualTo(1), "exactly one break");
            PartBroken broken = sim.Events.Broken[0];
            Assert.That(broken.Vehicle, Is.EqualTo(vehicle.Id));
            Assert.That(broken.PartInstanceId, Is.EqualTo(2), "the c2–c3 joint");
            Assert.That(broken.Component, Is.EqualTo(LoadComponent.Compression));
            Assert.That(broken.Load, Is.EqualTo(JointLoad).Within(1e-9).Percent);
            Assert.That(broken.Limit, Is.EqualTo(JointLoad / 1.01).Within(1e-9).Percent);
            Assert.That(sim.Events.Separations, Is.Empty, "a break is not a staging event");
            Assert.That(vehicle.MaxStructuralLoad.Utilisation, Is.EqualTo(1.01).Within(1e-9), "the peak holds the failure");

            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(2));
            VehicleState debris = sim.Universe.Vehicles[1];
            Assert.That(Ids(vehicle), Is.EqualTo(new[] { 0, 1 }), "the root side keeps the id");
            Assert.That(Ids(debris), Is.EqualTo(new[] { 2 }));
            Assert.That(debris.MaxStructuralLoad.Utilisation, Is.EqualTo(1.01).Within(1e-9), "the piece flew the same flight: same peak");
            VehicleCreated created = sim.Events.Created[sim.Events.Created.Count - 1];
            Assert.That(created.Vehicle == debris.Id && created.Origin == vehicle.Id, Is.True, "the piece announced");

            // Stages [c3], [c1 c3], [c2] with the first fired: each piece keeps the activations it has parts in.
            Assert.That(vehicle.Stages, Is.EqualTo(new List<int[]> { new[] { 0 }, new[] { 1 } }));
            Assert.That(vehicle.CurrentStage, Is.EqualTo(0));
            Assert.That(debris.Stages, Is.EqualTo(new List<int[]> { new[] { 2 }, new[] { 2 } }));
            Assert.That(debris.CurrentStage, Is.EqualTo(1));

            // The step's thrust (on c3) goes with c3: integration moves each piece by its own forces.
            Assert.That(vehicle.Forces.Force.Magnitude, Is.LessThan(1e-9));
            Assert.That(Vector3d.Distance(debris.Forces.Force, new Vector3d(0, 0, Thrust)), Is.LessThan(1e-9));
            Assert.That(debris.Forces.Parts.Count == 1 && debris.Forces.Parts[0].PartIndex == 0 && debris.Forces.Parts.StepIndex == step.StepIndex, Is.True);

            // The reader describes the pieces right away, not the pre-break list: one connection per non-root part.
            AssertDescribesItsOwnParts(sim, vehicle);
            AssertDescribesItsOwnParts(sim, debris);
            // c1 + c2 under no force (c3's thrust left with c3): the c1–c2 joint carries nothing.
            Assert.That(sim.StructureReader.Connections(vehicle.Id)[0].Utilisation, Is.LessThan(1e-9));
        }

        /// <summary>
        /// A stack on a hold-down whose joint is weak in tension: once its engine pulls harder than the stack weighs, the
        /// clamp joint fails (tension = thrust − weight above it, past its 20 kN). Only the clamp piece is still clamped:
        /// it stays on the pad; the stack flies free on its own thrust instead of hanging in mid-air on a support it no
        /// longer has.
        /// </summary>
        [Test]
        public void A_clamped_stack_that_breaks_off_its_clamp_flies_free_and_the_clamp_stays()
        {
            var parts = new List<PartDefinition>(TestParts.Definitions())
            {
                new PartDefinition("weak-clamp", "Weak hold-down", TestParts.ClampDry, 0.2, 1.0, Vector3d.Zero, TestParts.StackNodes(0.5),
                    new IPartModuleDefinition[] { new LaunchClampModuleDefinition() }, null, new StructuralLimits(1e9, 20000, 1e9, 1e9, 1e9)),
            };
            TestSimulation sim = TestSimulation.Earth(new PartCatalog(parts.ToArray()));
            VehicleState vehicle = sim.SpawnOnPad(new VehicleBlueprint("Clamped", new[]
            {
                TestParts.Root(TestParts.Pod, "pod"),
                TestParts.Below(TestParts.TankS2, "tank-s2", TestParts.Pod, -3.0),
                TestParts.Below(TestParts.EngineS2, "engine-s2", TestParts.TankS2, -6.0),
                TestParts.Below(TestParts.Clamp, "weak-clamp", TestParts.EngineS2, -7.5),
            }, new[] { new BlueprintStage(new[] { TestParts.EngineS2 }), new BlueprintStage(new[] { TestParts.Clamp }) }), TestVehicles.Cape);

            // Ignite (stage 0) without releasing the clamp (stage 1).
            sim.Input(vehicle, 1, AttitudeMode.StabilityAssist, Vector3d.Zero, 1);
            sim.StepUntil(() => sim.Events.Broken.Count > 0, 50);

            PartBroken broken = sim.Events.Broken[0];
            Assert.That(broken.PartInstanceId == TestParts.Clamp && broken.Component == LoadComponent.Tension, Is.True, "the clamp joint, in tension");
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(2));
            VehicleState clamp = sim.Universe.Vehicles[1];
            Assert.That(Ids(clamp), Is.EqualTo(new[] { TestParts.Clamp }));
            Assert.That(vehicle.Situation, Is.EqualTo(Situation.Flying), "the unclamped stack is free");
            Assert.That(vehicle.SurfaceAnchor.IsSet, Is.False);
            Assert.That(clamp.Situation, Is.EqualTo(Situation.Prelaunch), "the clamp still holds itself");
            Assert.That(sim.Events.Situations.Exists(e => e.Vehicle == vehicle.Id && e.From == Situation.Prelaunch && e.To == Situation.Flying), Is.True);

            // T/W ≈ 2.1: over 2 s the stack climbs some 20 m (a ≈ 11 m/s²); the clamp does not move off the pad.
            double stackStart = vehicle.Position.Magnitude, clampStart = clamp.Position.Magnitude;
            sim.Steps(100);
            Assert.That(vehicle.Position.Magnitude - stackStart, Is.GreaterThan(10.0), "the stack climbs on its own thrust");
            Assert.That(System.Math.Abs(clamp.Position.Magnitude - clampStart), Is.LessThan(1e-3), "the clamp stays on the pad");
            Assert.That(clamp.Situation, Is.EqualTo(Situation.Prelaunch));
        }

        /// <summary>
        /// The stack landed with no clamp, standing on c3 (gravity −Z) or upside down on c1 (gravity +Z), its c2–c3 joint
        /// weak (it carries 3 t·g either way: c1 + c2 pressing on c3, or c3 hanging from c2). The joint breaks; only the piece
        /// in ground contact — the one holding the stack's lowest point — stays landed and keeps the anchor; the other flies.
        /// </summary>
        [TestCase(-1.0)]
        [TestCase(+1.0)]
        public void A_landed_unclamped_stack_that_breaks_stays_held_only_in_the_piece_on_the_ground(double gravitySense)
        {
            const double g = 9.80665;
            double load = (Masses[0] + Masses[1]) * g, limit = load / 1.01;
            Assert.That(Masses[2] * g, Is.EqualTo(load), "the same joint load either way up");
            TestSimulation sim = NewSim(new StructuralLimits(limit, limit, 1e12, 1e12, 1e12));
            VehicleState vehicle = Spawn(sim, Situation.Landed);
            vehicle.Forces.GravityAcceleration = new Vector3d(0, 0, gravitySense * g);
            new StructurePhase(sim.StructuralModel, sim.Separation, sim.Mass, sim.Events).Step(sim.Universe, Step(sim));

            Assert.That(sim.Events.Broken.Count, Is.EqualTo(1));
            Assert.That(sim.Events.Broken[0].PartInstanceId, Is.EqualTo(2), "the c2–c3 joint");
            VehicleState debris = sim.Universe.Vehicles[1];
            Assert.That(Ids(vehicle), Is.EqualTo(new[] { 0, 1 }));
            Assert.That(Ids(debris), Is.EqualTo(new[] { 2 }));

            bool standingOnC3 = gravitySense < 0;
            VehicleState grounded = standingOnC3 ? debris : vehicle, freed = standingOnC3 ? vehicle : debris;
            Assert.That(grounded.Situation, Is.EqualTo(Situation.Landed), "the piece on the ground stays held");
            Assert.That(freed.Situation, Is.EqualTo(Situation.Flying), "the other is free");
            Assert.That(freed.SurfaceAnchor.IsSet, Is.False);
            Assert.That(sim.Events.Situations.Exists(e => e.Vehicle == vehicle.Id && e.To == Situation.Flying), Is.EqualTo(standingOnC3),
                "the vehicle's id announces leaving the ground only when it does");
        }

        /// <summary>
        /// A two-stage stack under the ascent program whose interstage ring fails in compression on the first-stage burn:
        /// the upper stage keeps the vehicle (the pod) with an unlit engine and a stage left, which the program would light
        /// — but the program disengages when its vehicle's part set changes through a break, so no further stage is asked for.
        /// </summary>
        [Test]
        public void A_break_disengages_the_ascent_program_and_it_stages_nothing_more()
        {
            var parts = new List<PartDefinition>(TestParts.Definitions())
            {
                new PartDefinition("ring", "Weak ring", 100, 1.0, 0.5, Vector3d.Zero, TestParts.StackNodes(0.25), null, null,
                    new StructuralLimits(60000, 1e9, 1e9, 1e9, 1e9)),
            };
            TestSimulation sim = TestSimulation.Earth(new PartCatalog(parts.ToArray()));
            const int ring = 10;
            double radius = sim.Catalog.Get(TestSimulation.Body).Radius + 150000;
            VehicleState vehicle = sim.Spawn(new VehicleBlueprint("Two-stage", new[]
            {
                TestParts.Root(TestParts.Pod, "pod"),
                TestParts.Below(TestParts.TankS2, "tank-s2", TestParts.Pod, -3.0),
                TestParts.Below(TestParts.EngineS2, "engine-s2", TestParts.TankS2, -6.0),
                TestParts.Below(ring, "ring", TestParts.EngineS2, -7.25),
                TestParts.Below(TestParts.TankS1, "tank-s1", ring, -12.5),
                TestParts.Below(TestParts.EngineS1, "engine-s1", TestParts.TankS1, -18.5),
            }, new[] { new BlueprintStage(new[] { TestParts.EngineS1 }), new BlueprintStage(new[] { TestParts.EngineS2 }) }),
                new Vector3d(radius, 0, 0), Vector3d.Zero, QuaternionD.AxisAngle(Vector3d.UnitY, 0.5 * System.Math.PI), Situation.Flying);
            sim.Inputs.Write(vehicle.Id, new ControlInput(0, 0, 0, 0, AttitudeMode.StabilityAssist, Vector3d.Zero, 0).WithAscent(Sim.AscentMission.Parameters));

            // The program lights stage 0; the ring's lower joint carries the upper stage and the ring at ≈ 21 m/s² (≈ 100 kN)
            // and fails.
            sim.StepUntil(() => sim.Events.Broken.Count > 0, 100);
            Assert.That(sim.Events.Broken[0].PartInstanceId, Is.EqualTo(TestParts.TankS1));
            Assert.That(Ids(vehicle), Is.EqualTo(new[] { TestParts.Pod, TestParts.TankS2, TestParts.EngineS2, ring }), "the pod's side keeps the vehicle");
            Assert.That(vehicle.CurrentStage < vehicle.StageCount, Is.True, "a stage is left to light");
            int requests = vehicle.Commands.LastStageRequestCount, stage = vehicle.CurrentStage;

            sim.Steps(1);
            Assert.That(sim.Inputs.TryRead(vehicle.Id, out ControlInput input) && !input.AscentEngaged, Is.True, "the program disengaged");
            Assert.That(input.AscentOutcome, Is.EqualTo(AscentOutcome.BrokenUp), "and says why");

            sim.Steps(100);
            Assert.That(sim.Inputs.TryRead(vehicle.Id, out input) && !input.AscentEngaged, Is.True, "and stays off");
            Assert.That(input.StageRequestCount, Is.LessThanOrEqualTo(requests), "no further stage requested");
            Assert.That(vehicle.Commands.LastStageRequestCount, Is.EqualTo(requests));
            Assert.That(vehicle.CurrentStage, Is.EqualTo(stage), "nothing activated");
        }

        /// <summary>
        /// A weak ring under a pod on a burning stage: its lower joint carries pod and ring at F/m, which grows as propellant
    /// drains until, some 17 s in, it passes 25 kN. Run at physics warp: a frame of several fixed steps whose last step
    /// breaks the ring. After the frame
        /// the structure reader and the events describe the two pieces — each piece's loads on its own parts only — not
        /// the vehicle before the break.
        /// </summary>
        [Test]
        public void A_break_in_a_multi_step_warped_frame_leaves_the_reader_and_events_on_the_pieces()
        {
            int breakSteps;
            {
                TestSimulation probe = WeakRingSim(out VehicleState probeVehicle);
                probe.StepUntil(() => probe.Events.Broken.Count > 0, 2000);
                breakSteps = (int)probe.Universe.StepCount;
            }

            TestSimulation sim = WeakRingSim(out VehicleState vehicle);
            int warp = (int)sim.Settings.MaxPhysicsWarpRate;
            Assert.That(warp, Is.GreaterThan(1));
            sim.Steps(breakSteps - warp);
            Assert.That(sim.Events.Broken, Is.Empty);

            sim.Clock.RequestWarpRate(warp);
            sim.Coordinator.Advance(sim.Settings.FixedStep);
            Assert.That(sim.Coordinator.StepsLastFrame, Is.EqualTo(warp), "one frame of several steps");
            Assert.That(sim.Universe.StepCount, Is.EqualTo(breakSteps), "the break was its last step");

            Assert.That(sim.Events.Broken.Count, Is.EqualTo(1));
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(2));
            VehicleState piece = sim.Universe.Vehicles[1];
            VehicleCreated created = sim.Events.Created[sim.Events.Created.Count - 1];
            Assert.That(created.Vehicle == piece.Id && created.Origin == vehicle.Id && sim.Events.Broken[0].Vehicle == vehicle.Id, Is.True);
            Assert.That(breakSteps, Is.GreaterThan(warp), "the break comes mid-burn");
            Assert.That(Ids(vehicle), Is.EqualTo(new[] { TestParts.Pod, 10 }));
            AssertDescribesItsOwnParts(sim, vehicle);
            AssertDescribesItsOwnParts(sim, piece);
        }

        static TestSimulation WeakRingSim(out VehicleState vehicle)
        {
            var parts = new List<PartDefinition>(TestParts.Definitions())
            {
                new PartDefinition("ring", "Weak ring", 100, 1.0, 0.5, Vector3d.Zero, TestParts.StackNodes(0.25), null, null,
                    new StructuralLimits(25000, 1e9, 1e9, 1e9, 1e9)),
            };
            var sim = new TestSimulation(new PointMassGravity(0), new VacuumAtmosphere(), new VacuumAmbient(), new NoTerrain(), new PartCatalog(parts.ToArray()));
            vehicle = sim.SpawnFlying(new VehicleBlueprint("Ring", new[]
            {
                TestParts.Root(TestParts.Pod, "pod"),
                TestParts.Below(10, "ring", TestParts.Pod, -1.25),
                TestParts.Below(TestParts.TankS2, "tank-s2", 10, -3.5),
                TestParts.Below(TestParts.EngineS2, "engine-s2", TestParts.TankS2, -6.5),
            }, new[] { new BlueprintStage(new[] { TestParts.EngineS2 }) }));
            sim.Input(vehicle, 1, AttitudeMode.StabilityAssist, Vector3d.Zero, 1);
            return sim;
        }

        /// <summary>The reader holds one load per non-root part of <paramref name="piece"/>, each at a joint of its own.</summary>
        static void AssertDescribesItsOwnParts(TestSimulation sim, VehicleState piece)
        {
            IReadOnlyList<ConnectionLoad> loads = sim.StructureReader.Connections(piece.Id);
            Assert.That(loads.Count, Is.EqualTo(piece.Parts.Count - 1), piece.Id + " connections");
            for (int i = 0; i < loads.Count; i++)
            {
                Assert.That(piece.IndexOfPart(loads[i].ChildPartInstanceId), Is.GreaterThanOrEqualTo(0), piece.Id + " joint on its own part");
                Assert.That(piece.IndexOfPart(loads[i].ParentPartInstanceId), Is.GreaterThanOrEqualTo(0), piece.Id + " parent on its own part");
            }

            Assert.That(sim.StructureReader.TryGet(piece.Id, out StructureReadout readout), Is.True);
            Assert.That(readout.IsLoaded, Is.EqualTo(piece.Parts.Count > 1));
            Assert.That(!readout.IsLoaded || piece.IndexOfPart(readout.Worst.ChildPartInstanceId) >= 0, Is.True, piece.Id + " worst joint on its own part");
        }

        [Test]
        public void A_joint_at_99_percent_holds()
        {
            TestSimulation sim = BreakStep(0.99, out VehicleState vehicle, out _);
            Assert.That(sim.Events.Broken, Is.Empty);
            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(1));
            Assert.That(vehicle.Structure.Worst.Utilisation, Is.EqualTo(0.99).Within(1e-9));
            Assert.That(vehicle.Structure.Worst.ChildPartInstanceId, Is.EqualTo(2));
        }

        [Test]
        public void A_break_of_a_spinning_moving_vehicle_conserves_linear_and_angular_momentum()
        {
            TestSimulation sim = NewSim();
            VehicleState vehicle = sim.Spawn(Blueprint(), new Vector3d(7.0e6, -1.2e6, 3.0e5), new Vector3d(-1200, 7400, 300),
                QuaternionD.AxisAngle(new Vector3d(1, 2, 3).Normalized, 0.7), Situation.Flying);
            vehicle.AngularVelocity = new Vector3d(0.3, -0.2, 0.5);
            Vector3d p0 = LinearMomentum(sim), l0 = AngularMomentum(sim);

            sim.Separation.Break(sim.Universe, vehicle, 1);

            Assert.That(sim.Universe.Vehicles.Count, Is.EqualTo(2));
            Assert.That((LinearMomentum(sim) - p0).Magnitude, Is.LessThan(1e-9 * p0.Magnitude), "linear momentum");
            Assert.That((AngularMomentum(sim) - l0).Magnitude, Is.LessThan(1e-9 * l0.Magnitude), "angular momentum");
        }

        /// <summary>
        /// A pod on a weak ring over a burning stage: the ring's compression (pod mass × acceleration) grows as propellant
        /// drains until the ring fails mid-burn. Run twice through the whole loop: bit-identical, one break.
        /// </summary>
        [Test]
        public void A_break_in_the_loop_is_deterministic()
        {
            ulong first = WeakRingRun(out int breaks, out int vehicles);
            ulong second = WeakRingRun(out _, out _);
            Assert.That(breaks, Is.EqualTo(1), "the ring failed once");
            Assert.That(vehicles, Is.EqualTo(2));
            Assert.That(second, Is.EqualTo(first), "bit-identical");
        }

        static ulong WeakRingRun(out int breaks, out int vehicles)
        {
            var parts = new List<PartDefinition>(TestParts.Definitions())
            {
                new PartDefinition("ring", "Weak ring", 100, 1.0, 0.5, Vector3d.Zero, TestParts.StackNodes(0.25), null, null,
                    new StructuralLimits(25000, 1e9, 1e9, 1e9, 1e9)),
            };
            var sim = new TestSimulation(new PointMassGravity(0), new VacuumAtmosphere(), new VacuumAmbient(), new NoTerrain(), new PartCatalog(parts.ToArray()));
            VehicleState vehicle = sim.SpawnFlying(new VehicleBlueprint("Ring", new[]
            {
                TestParts.Root(TestParts.Pod, "pod"),
                TestParts.Below(10, "ring", TestParts.Pod, -1.25),
                TestParts.Below(TestParts.TankS2, "tank-s2", 10, -3.5),
                TestParts.Below(TestParts.EngineS2, "engine-s2", TestParts.TankS2, -6.5),
            }, new[] { new BlueprintStage(new[] { TestParts.EngineS2 }) }));

            sim.Input(vehicle, 1, AttitudeMode.StabilityAssist, Vector3d.Zero, 1);
            sim.Steps(1000);
            breaks = sim.Events.Broken.Count;
            vehicles = sim.Universe.Vehicles.Count;
            return StateHash.Of(sim.Universe);
        }

        static int[] Ids(VehicleState vehicle)
        {
            var ids = new int[vehicle.Parts.Count];
            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = vehicle.Parts[i].InstanceId;
            }

            return ids;
        }

        static Vector3d LinearMomentum(TestSimulation sim)
        {
            Vector3d p = Vector3d.Zero;
            foreach (VehicleState v in sim.Universe.Vehicles)
            {
                p += v.Velocity * sim.Mass.Get(v).Mass;
            }

            return p;
        }

        static Vector3d AngularMomentum(TestSimulation sim)
        {
            Vector3d l = Vector3d.Zero;
            foreach (VehicleState v in sim.Universe.Vehicles)
            {
                MassProperties mp = sim.Mass.Get(v);
                l += Vector3d.Cross(v.Position, v.Velocity * mp.Mass) + v.Attitude.Rotate(mp.Inertia * v.AngularVelocity);
            }

            return l;
        }
    }
}

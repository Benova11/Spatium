using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Atmosphere;
using Spatium.Core.Gravity;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Structure
{
    /// <summary>
    /// The limit rule (<see cref="StructuralLimitRules"/>) against hand calculation from NASA SP-8007, the tank-pressure
    /// preload in the structural model, and Newton's third law at every joint whichever part is the root.
    /// </summary>
    public sealed class StructuralRulesTests
    {
        static readonly IPartModuleDefinition[] Shell = System.Array.Empty<IPartModuleDefinition>();
        static readonly IPartModuleDefinition[] Tank = { new TankModuleDefinition(TestParts.Lox, 1000) };

        /// <summary>
        /// A 3.7 m barrel on the fallback wall t = r/370 = 5 mm: σ_cl = 0.605·E·t/r = 119.36 MPa; φ = √370/16 = 1.2022, so
        /// SP-8007 gives γ = 1 − 0.901·(1 − e^−φ) = 0.3698 in compression and 1 − 0.731·(1 − e^−φ) = 0.4887 in bending
        /// unpressurised, 0.8 for both pressurised: N_c = γ·σ_cl·2πrt = 2.565 MN / 5.550 MN, M_b = γ_b·σ_cl·πr²t =
        /// 3.136 MN·m / 5.134 MN·m; N_t = 250 MPa·2πrt = 14.53 MN; the tank's preload p·πr² at 2.5 bar = 2.688 MN.
        /// </summary>
        [Test]
        public void Fallback_barrel_limits_match_SP_8007_by_hand_unpressurised_and_pressurised()
        {
            StructuralLimits shell = StructuralLimitRules.For(1.85, 5, Shell);
            StructuralLimits tank = StructuralLimitRules.For(1.85, 5, Tank);

            Assert.That(shell.MaxCompression, Is.EqualTo(2.5653e6).Within(0.01).Percent, "unpressurised N_c");
            Assert.That(shell.MaxBending, Is.EqualTo(3.1360e6).Within(0.01).Percent, "unpressurised M_b");
            Assert.That(shell.MaxTension, Is.EqualTo(14.530e6).Within(0.01).Percent, "N_t");
            Assert.That(shell.PressurePreload, Is.EqualTo(0), "no pressure, no preload");
            Assert.That(tank.MaxCompression, Is.EqualTo(5.5499e6).Within(0.01).Percent, "pressurised N_c");
            Assert.That(tank.MaxBending, Is.EqualTo(5.1337e6).Within(0.01).Percent, "pressurised M_b");
            Assert.That(tank.PressurePreload, Is.EqualTo(2.6880e6).Within(0.01).Percent, "2.5 bar on a 3.7 m barrel");
        }

        /// <summary>
        /// Wall sizing to a design compression, pressurised (γ = 0.8, below the material cap): t = √(N/(0.8·0.605·E·2π)).
        /// LV-9's 9 m stages (N_c ≥ 116 MN ≈ 1.4 × 82.6 MN): t = 22.9 mm at σ = 179 MPa; its 3.7 m third stage at 16 MN:
        /// t = 8.49 mm at 162 MPa, carrying 270 t at 4 g (10.59 MN) at 66 % (49 % with its 2.69 MN preload) — ≥ 20 % margin.
        /// </summary>
        [TestCase(4.5, 116e6, 0.022859)]
        [TestCase(1.85, 16e6, 0.0084896)]
        public void A_pressurised_barrel_sized_to_a_design_compression_carries_it(double radius, double designCompression, double wall)
        {
            Assert.That(StructuralLimitRules.WallFor(radius, designCompression, TankModuleDefinition.DefaultUllagePressure), Is.EqualTo(wall).Within(0.01).Percent);
            StructuralLimits limits = StructuralLimitRules.ForDesignCompression(radius, 8, Tank, designCompression);
            Assert.That(limits.MaxCompression, Is.EqualTo(designCompression).Within(1e-6).Percent);
            if (radius < 2)
            {
                double load = 270e3 * 4 * 9.80665;
                Assert.That(load / limits.MaxCompression, Is.LessThan(1 / 1.2), "270 t at 4 g with 20 % margin");
            }
        }

        /// <summary>
        /// Two pressurised 3.7 m tanks (2.5 bar) floating free and unloaded: the joint passes no load, but each tank's wall
        /// carries its preload, 2.688 MN in tension — the governing component. Pushed together by a thrust that compresses
        /// the joint by N, each wall passes N − P.
        /// </summary>
        [Test]
        public void Tank_pressure_preloads_the_barrel_in_tension_and_relieves_compression()
        {
            TestSimulation sim = TankPair(out VehicleState vehicle);
            var loads = new StructuralLoads();
            StepContext step = StructureTestStack.Step(sim);
            sim.StructuralModel.Evaluate(vehicle, in step, loads);
            Assert.That(loads[0].Axial, Is.EqualTo(0).Within(1e-6), "no joint load");
            Assert.That(loads[0].Governing, Is.EqualTo(LoadComponent.Tension));
            Assert.That(loads[0].Load, Is.EqualTo(2.6880e6).Within(0.01).Percent, "p·πr² in tension");

            // 8 MN of thrust on the lower tank: the joint carries the upper tank's share, m_upper·a = 4 MN (equal masses).
            const double thrust = 8e6;
            StructureTestStack.Push(vehicle, in step, 1, new Vector3d(0, 0, thrust), new Vector3d(0, 0, -8), sim.Mass.Get(vehicle).CentreOfMass);
            sim.StructuralModel.Evaluate(vehicle, in step, loads);
            StructuralLimits limits = sim.Parts.Get("tank-pair").Structure;
            Assert.That(loads[0].Axial, Is.EqualTo(0.5 * thrust).Within(1e-6).Percent, "the joint load (preload excluded)");
            Assert.That(loads[0].Governing, Is.EqualTo(LoadComponent.Compression));
            Assert.That(loads[0].Utilisation, Is.EqualTo((0.5 * thrust - limits.PressurePreload) / limits.MaxCompression).Within(1e-9), "(N − P)/N_c");
            Assert.That(loads[0].DesignLimitUtilisation, Is.EqualTo(1.4 * loads[0].Utilisation).Within(1e-12), "design limit = failure / 1.4");
        }

        static TestSimulation TankPair(out VehicleState vehicle)
        {
            var sim = new TestSimulation(new PointMassGravity(0), new VacuumAtmosphere(), new VacuumAmbient(), new NoTerrain(), new PartCatalog(new[]
            {
                new PartDefinition("tank-pair", "Tank", 10000, 1.85, 8, Vector3d.Zero, TestParts.StackNodes(4), Tank),
            }));
            vehicle = sim.Spawn(new VehicleBlueprint("Tanks", new[] { TestParts.Root(0, "tank-pair"), TestParts.Below(1, "tank-pair", 0, -8) }, new BlueprintStage[0]),
                new Vector3d(7e6, 0, 0), Vector3d.Zero, QuaternionD.Identity, Situation.Flying);
            return sim;
        }

        /// <summary>
        /// Newton's third law: the load a joint carries does not depend on which side is the parent. A four-part stack
        /// (masses 1–4 t) spinning and pushed at both ends and from the side, its tree rooted at the top and then at the
        /// bottom: every joint shows the same |axial|, shear and bending (to round-off).
        /// </summary>
        [Test]
        public void Re_rooting_the_part_tree_gives_the_same_joint_loads()
        {
            Dictionary<(int, int), ConnectionLoad> top = Loads(rootAtTop: 1), bottom = Loads(rootAtTop: 0);
            Assert.That(top.Count, Is.EqualTo(3));
            foreach (KeyValuePair<(int, int), ConnectionLoad> joint in top)
            {
                ConnectionLoad other = bottom[joint.Key];
                double scale = 1e-9 * (System.Math.Abs(joint.Value.Axial) + joint.Value.Shear + joint.Value.Bending);
                Assert.That(System.Math.Abs(other.Axial), Is.EqualTo(System.Math.Abs(joint.Value.Axial)).Within(scale), $"{joint.Key} |axial|");
                Assert.That(other.Shear, Is.EqualTo(joint.Value.Shear).Within(scale), $"{joint.Key} shear");
                Assert.That(other.Bending, Is.EqualTo(joint.Value.Bending).Within(scale), $"{joint.Key} bending");
                Assert.That(joint.Value.Bending, Is.GreaterThan(0), "the case bends the joint");
            }
        }

        /// <summary>The four-part stack's joint loads keyed by (upper id, lower id), rooted at the top (1) or the bottom (0).</summary>
        static Dictionary<(int, int), ConnectionLoad> Loads(int rootAtTop)
        {
            const int parts = 4;
            var definitions = new List<PartDefinition>();
            for (int i = 0; i < parts; i++)
            {
                definitions.Add(new PartDefinition("p" + i, "p" + i, 1000 * (i + 1), 1.0, 2.0, Vector3d.Zero, TestParts.StackNodes(1.0), null, null,
                    StructureTestStack.Strong));
            }

            var sim = new TestSimulation(new PointMassGravity(0), new VacuumAtmosphere(), new VacuumAmbient(), new NoTerrain(), new PartCatalog(definitions));
            var placements = new List<PartPlacement>();
            for (int k = 0; k < parts; k++)
            {
                // Part i sits at z = −2i; rooted at the top the list runs down (each hangs by its top node), else up.
                int i = rootAtTop == 1 ? k : parts - 1 - k;
                var at = new Vector3d(0, 0, -2.0 * i);
                placements.Add(k == 0
                    ? new PartPlacement(i, "p" + i, -1, "", "", at, QuaternionD.Identity)
                    : rootAtTop == 1
                        ? new PartPlacement(i, "p" + i, i - 1, "top", "bottom", at, QuaternionD.Identity)
                        : new PartPlacement(i, "p" + i, i + 1, "bottom", "top", at, QuaternionD.Identity));
            }

            VehicleState vehicle = sim.Spawn(new VehicleBlueprint("Column", placements, new BlueprintStage[0]), new Vector3d(7e6, 0, 0), Vector3d.Zero,
                QuaternionD.Identity, Situation.Flying);
            vehicle.AngularVelocity = new Vector3d(0.3, -0.2, 0.1);
            StepContext step = StructureTestStack.Step(sim);
            Vector3d com = sim.Mass.Get(vehicle).CentreOfMass;
            StructureTestStack.Push(vehicle, in step, vehicle.IndexOfPart(3), new Vector3d(2e3, 0, 5e4), new Vector3d(0, 0, -7), com);
            StructureTestStack.Push(vehicle, in step, vehicle.IndexOfPart(0), new Vector3d(0, -3e3, -1e4), new Vector3d(0.5, 0, 1), com);
            StructureTestStack.Push(vehicle, in step, vehicle.IndexOfPart(1), new Vector3d(4e3, 1e3, 0), new Vector3d(0, 1, -2), com);

            var loads = new StructuralLoads();
            sim.StructuralModel.Evaluate(vehicle, in step, loads);
            var byJoint = new Dictionary<(int, int), ConnectionLoad>();
            foreach (ConnectionLoad load in loads)
            {
                byJoint[(System.Math.Min(load.ParentPartInstanceId, load.ChildPartInstanceId), System.Math.Max(load.ParentPartInstanceId, load.ChildPartInstanceId))] = load;
            }

            return byJoint;
        }
    }
}

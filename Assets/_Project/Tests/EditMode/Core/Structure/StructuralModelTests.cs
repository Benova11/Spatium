using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;
using static Spatium.Tests.EditMode.Core.Structure.StructureTestStack;

namespace Spatium.Tests.EditMode.Core.Structure
{
    /// <summary>
    /// The rigid structural model's connection loads against hand solutions (<see cref="StructureTestStack"/>: cylinders of
    /// 1, 2, 3 t at z = 0, −2, −4, joints at −1 and −3; the vehicle frame is the inertial frame, identity attitude).
    /// Loads are listed in part order: [0] is the c1–c2 joint, [1] the c2–c3 joint.
    /// </summary>
    public sealed class StructuralModelTests
    {
        const double G = 9.80665;
        const double Relative = 1e-9;

        static StructuralLoads Evaluate(TestSimulation sim, VehicleState vehicle, in StepContext step)
        {
            var loads = new StructuralLoads();
            sim.StructuralModel.Evaluate(vehicle, in step, loads);
            Assert.That(loads.IsLoaded && loads.Count == 2, Is.True);
            return loads;
        }

        [Test]
        public void Standing_column_held_under_1_g_carries_the_weight_above_each_joint_in_compression()
        {
            TestSimulation sim = NewSim();
            VehicleState vehicle = Spawn(sim, Situation.Landed);
            vehicle.Forces.GravityAcceleration = new Vector3d(0, 0, -G);
            StructuralLoads loads = Evaluate(sim, vehicle, Step(sim));

            double weight = TotalMass * G;
            Assert.That(loads[0].Axial, Is.EqualTo(Masses[0] * G).Within(1e-6).Percent, "c1 on c2");
            Assert.That(loads[1].Axial, Is.EqualTo((Masses[0] + Masses[1]) * G).Within(1e-6).Percent, "c1 + c2 on c3");
            for (int k = 0; k < 2; k++)
            {
                Assert.That(loads[k].Shear, Is.LessThan(1e-9 * weight), "no shear");
                Assert.That(loads[k].Bending, Is.LessThan(1e-9 * weight), "no bending");
                Assert.That(loads[k].Governing, Is.EqualTo(LoadComponent.Compression));
            }
        }

        [Test]
        public void Column_under_thrust_in_free_space_compresses_each_joint_by_the_mass_above_times_the_acceleration()
        {
            TestSimulation sim = NewSim();
            VehicleState vehicle = Spawn(sim, Situation.Flying);
            StepContext step = Step(sim);
            const double thrust = 60000;
            Push(vehicle, in step, 2, new Vector3d(0, 0, thrust), new Vector3d(0, 0, Centres[2] - 0.5 * Length), new Vector3d(0, 0, CentreOfMass));
            StructuralLoads loads = Evaluate(sim, vehicle, in step);

            double a = thrust / TotalMass;
            Assert.That(loads[0].Axial, Is.EqualTo(Masses[0] * a).Within(Relative * thrust));
            Assert.That(loads[1].Axial, Is.EqualTo((Masses[0] + Masses[1]) * a).Within(Relative * thrust));
            Assert.That(loads[0].Shear + loads[1].Shear + loads[0].Bending + loads[1].Bending, Is.LessThan(Relative * thrust));
        }

        /// <summary>
        /// A transverse force P (+X) at the nose (z_n = +1) of the free rigid stack. Hand solution (free-free rigid beam):
        /// the stack translates with a = P/M and rotates with α_y = P(z_n − z_c)/I_yy, I_yy = Σ[m(3r² + L²)/12 + m(z − z_c)²];
        /// an element at z accelerates by a_x(z) = a + α_y(z − z_c). Nothing acts on the part below a joint at z_j but the
        /// joint, so the joint carries that sub-stack's inertia: shear V = Σ_below m·a_x(z), bending about the joint
        /// M = Σ_below [m(3r² + L²)/12·α_y + m(z − z_j)·a_x(z)] (the parts' own rotational inertia plus the moment of their
        /// translational inertia), no axial load.
        /// </summary>
        [Test]
        public void Transverse_nose_load_on_a_free_stack_gives_the_free_free_rigid_beam_shear_and_bending()
        {
            TestSimulation sim = NewSim();
            VehicleState vehicle = Spawn(sim, Situation.Flying);
            StepContext step = Step(sim);
            const double p = 5000, nose = 0.5 * Length;
            double zc = CentreOfMass;
            Push(vehicle, in step, 0, new Vector3d(p, 0, 0), new Vector3d(0, 0, nose), new Vector3d(0, 0, zc));
            StructuralLoads loads = Evaluate(sim, vehicle, in step);

            double own = (3 * Radius * Radius + Length * Length) / 12.0;
            double iyy = 0;
            for (int i = 0; i < 3; i++)
            {
                iyy += Masses[i] * own + Masses[i] * (Centres[i] - zc) * (Centres[i] - zc);
            }

            double a = p / TotalMass, alpha = p * (nose - zc) / iyy;
            for (int joint = 1; joint <= 2; joint++)
            {
                double shear = 0, bending = 0;
                for (int i = joint; i < 3; i++)
                {
                    double ax = a + alpha * (Centres[i] - zc);
                    shear += Masses[i] * ax;
                    bending += Masses[i] * own * alpha + Masses[i] * (Centres[i] - Joints[joint]) * ax;
                }

                ConnectionLoad load = loads[joint - 1];
                TestContext.WriteLine($"joint {joint}: shear {load.Shear:F3} N (hand {shear:F3}), bending {load.Bending:F3} N·m (hand {bending:F3})");
                Assert.That(load.Shear, Is.EqualTo(System.Math.Abs(shear)).Within(Relative * p));
                Assert.That(load.Bending, Is.EqualTo(System.Math.Abs(bending)).Within(Relative * p));
                Assert.That(System.Math.Abs(load.Axial) + load.Torsion, Is.LessThan(Relative * p));
            }
        }

        /// <summary>
        /// Tumbling end over end at Ω about X with no force: each element accelerates toward the centre of mass by Ω²·(z − z_c),
        /// so a joint carries the centripetal load of the part below it — axial Ω²·Σ_below m(z − z_c), tension (negative)
        /// for parts below the centre of mass — and no shear or bending.
        /// </summary>
        [Test]
        public void Tumbling_stack_carries_the_centripetal_load_in_tension()
        {
            TestSimulation sim = NewSim();
            VehicleState vehicle = Spawn(sim, Situation.Flying);
            const double omega = 0.7;
            vehicle.AngularVelocity = new Vector3d(omega, 0, 0);
            StructuralLoads loads = Evaluate(sim, vehicle, Step(sim));

            double zc = CentreOfMass;
            double scale = omega * omega * TotalMass * 4;
            for (int joint = 1; joint <= 2; joint++)
            {
                double moment = 0;
                for (int i = joint; i < 3; i++)
                {
                    moment += Masses[i] * (Centres[i] - zc);
                }

                ConnectionLoad load = loads[joint - 1];
                Assert.That(load.Axial, Is.EqualTo(omega * omega * moment).Within(Relative * scale));
                Assert.That(load.Axial, Is.LessThan(0), "tension");
                Assert.That(load.Governing, Is.EqualTo(LoadComponent.Tension));
                Assert.That(load.Shear + load.Bending + load.Torsion, Is.LessThan(Relative * scale));
            }
        }

        /// <summary>
        /// A torque T about the stack's axis on the root part spins the whole stack up at α = T/I_zz (I_zz = Σ m r²/2); a joint
        /// twists by what the parts below it need, I_zz,below·α.
        /// </summary>
        [Test]
        public void Axial_torque_on_the_root_twists_each_joint_by_the_inertia_below_it()
        {
            TestSimulation sim = NewSim();
            VehicleState vehicle = Spawn(sim, Situation.Flying);
            const double torque = 1200;
            vehicle.Forces.Torque = new Vector3d(0, 0, torque);
            StructuralLoads loads = Evaluate(sim, vehicle, Step(sim));

            double alpha = torque / (0.5 * TotalMass * Radius * Radius);
            Assert.That(loads[0].Torsion, Is.EqualTo(0.5 * (Masses[1] + Masses[2]) * Radius * Radius * alpha).Within(Relative * torque));
            Assert.That(loads[1].Torsion, Is.EqualTo(0.5 * Masses[2] * Radius * Radius * alpha).Within(Relative * torque));
            Assert.That(loads[0].Governing, Is.EqualTo(LoadComponent.Torsion));
            Assert.That(loads[0].Shear + loads[0].Bending + System.Math.Abs(loads[0].Axial), Is.LessThan(Relative * torque));
        }

        /// <summary>
        /// LV-1 clamped on the pad, engines cold, through the whole step: the thrust structure holds it, so the tank above
        /// the thrust structure carries the weight of everything above in compression and each engine hangs from it in
        /// tension, by the step's gravity sample.
        /// </summary>
        [Test]
        public void LV1_on_the_pad_shows_its_weight_in_compression_above_the_clamps_and_its_engines_hanging_below()
        {
            TestSimulation sim = TestSimulation.Earth();
            VehicleState vehicle = sim.SpawnOnPad(TestVehicles.Lv1(), TestVehicles.Cape);
            sim.Steps(1);
            Assert.That(vehicle.Situation, Is.EqualTo(Situation.Prelaunch));

            double g = vehicle.Forces.GravityAcceleration.Magnitude;
            double below = sim.Mass.PartMass(vehicle, vehicle.IndexOfPart(TestVehicles.Lv1Mount)).Mass;
            double engine = sim.Mass.PartMass(vehicle, vehicle.IndexOfPart(TestVehicles.Lv1FirstBooster)).Mass;
            below += 9 * engine;
            double above = sim.Mass.Get(vehicle).Mass - below;

            Assert.That(sim.StructureReader.TryGet(vehicle.Id, out StructureReadout readout) && readout.IsLoaded, Is.True);
            foreach (ConnectionLoad load in sim.StructureReader.Connections(vehicle.Id))
            {
                if (load.ChildPartInstanceId == TestVehicles.Lv1Mount)
                {
                    Assert.That(load.Axial, Is.EqualTo(above * g).Within(1e-6).Percent, "the stack's weight on the thrust structure");
                }
                else if (load.ChildPartInstanceId == TestVehicles.Lv1FirstBooster)
                {
                    Assert.That(load.Axial, Is.EqualTo(-engine * g).Within(1e-5).Percent, "an engine hanging from it (round-off of the MN sums)");
                }

                Assert.That(load.Bending, Is.LessThan(1e-3 * above * g), "upright: no bending to speak of");
            }

            Assert.That(readout.Worst.Utilisation, Is.LessThan(0.6));
        }

        /// <summary>
        /// LV-1 idle on the pad: the upper tank's joint to the adapter is barely loaded (the light payload's weight), yet its
        /// pressurised wall carries the dome tension p·πr². The reported load is that wall's — P − N, with P = p·πr² reported
        /// as the preload — and the connection is marked pressure-governed, so a read-out does not call it the joint's tension.
        /// The shipping upper tank is sized for LV-9's third stage (a wall too thick for its tension to govern idle on LV-1),
        /// so the scenario takes it at a 1 MN design compression — a wall its 2.7 MN dome tension does govern.
        /// </summary>
        [Test]
        public void An_idle_pressurised_tank_reports_its_wall_tension_as_the_pressure_preload()
        {
            var parts = new System.Collections.Generic.List<PartDefinition>();
            foreach (PartDefinition part in TestVehicles.Lv1Definitions())
            {
                parts.Add(part.Id != "tank_3m7_l6_upper" ? part
                    : new PartDefinition(part.Id, part.Name, part.DryMass, part.Radius, part.Length, part.CentreOfMassOffset, part.AttachNodes, part.Modules, part.Aero,
                        StructuralLimitRules.ForDesignCompression(part.Radius, part.Length, part.Modules, 1.0e6)));
            }

            TestSimulation sim = TestSimulation.Earth(new PartCatalog(parts));
            VehicleState vehicle = sim.SpawnOnPad(TestVehicles.Lv1(), TestVehicles.Cape);
            sim.Steps(1);

            PartDefinition tank = sim.Parts.Get(vehicle.Parts[vehicle.IndexOfPart(TestVehicles.Lv1UpperTank)].DefinitionId);
            double preload = StructuralLimitRules.UllagePressure(tank.Modules) * System.Math.PI * tank.Radius * tank.Radius;
            Assert.That(preload, Is.GreaterThan(1e6), "a pressurised tank (2.5 bar on a 3.7 m barrel: ≈ 2.7 MN)");

            bool found = false;
            foreach (ConnectionLoad load in sim.StructureReader.Connections(vehicle.Id))
            {
                if (load.ChildPartInstanceId != TestVehicles.Lv1UpperTank)
                {
                    continue;
                }

                found = true;
                Assert.That(load.Axial, Is.GreaterThanOrEqualTo(0).And.LessThan(0.1 * preload), "the joint: the payload and fairing weight, small");
                Assert.That(load.Governing, Is.EqualTo(LoadComponent.Tension));
                Assert.That(load.PressurePreload, Is.EqualTo(preload).Within(1e-9).Percent);
                Assert.That(load.Load, Is.EqualTo(preload - load.Axial).Within(1e-9).Percent, "the wall's tension P − N");
                Assert.That(load.PressureGoverns, Is.True);
            }

            Assert.That(found, Is.True);
        }
    }
}

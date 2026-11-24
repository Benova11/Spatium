using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.VehicleSystems
{
    /// <summary>Attitude propellant against the M6 brief's §5 and §9 reference values (area 5).</summary>
    public sealed class AttitudePropellantTests
    {
        const double Degree = MathD.DegreesToRadians;

        /// <summary>Brief §9: the capsule (I 3,000 kg·m², ℓ 1.14 m, I_sp 285 s) slewing at 2°/s bang-coast-bang burns 2Iω/(ℓ·I_sp·g₀) = 0.0657 kg.</summary>
        [Test]
        public void A_slew_burns_two_I_omega_over_arm_and_isp() =>
            Assert.That(LimitCycle.SlewPropellant(3000, 2 * Degree, 1.14, 285), Is.EqualTo(0.0657).Within(0.5).Percent);

        /// <summary>Brief §9: the same capsule holding 2° on pulses (n 2, 220 N, 30 ms, I_sp,p 200 s) burns 20.9 kg/d about pitch.</summary>
        [Test]
        public void A_settled_hold_burns_the_limit_cycle() =>
            Assert.That(LimitCycle.MassRate(2, 220, 0.030, 1.14, 3000, 2 * Degree, 200) * 86400, Is.EqualTo(20.9).Within(0.05));

        /// <summary>
        /// The hold rule against the closed form on a rig of known inertia and arm (S6 astrodynamics review): a full 1,000 kg cylinder
        /// (r 2 m, L √24 m: I 3,000 kg·m² about pitch and yaw, 2,000 about roll) with a ring of four 220 N blocks of radius 1.14 m through its
        /// centre (arm 1.14 m about every axis), n 2, t 30 ms, I_sp,p 200 s, holding 2°: ṁ = (n·F·t)²·ℓ/(4·I·θ·I_sp,p·g₀) per axis — 20.889 kg/d
        /// about pitch — summed over the three axes, 1e-9 relative; and 0.1° twenty times as much (the 1/θ law).
        /// </summary>
        [Test]
        public void A_hold_on_a_known_rig_burns_the_closed_form_per_axis()
        {
            const double dry = 900, rcs = 100, radius = 2, arm = 1.14, theta = 2 * Degree;
            var modules = new List<IPartModuleDefinition>(TestSystems.RcsTanks(rcs))
            {
                new AttitudeThrusterModuleDefinition(4, TestSystems.RcsThrust, arm, 0, TestSystems.Propulsion(SupplyOrder.Primary)),
            };
            var parts = new PartCatalog(new[] { new PartDefinition("rig", "rig", dry, radius, System.Math.Sqrt(24), Vector3d.Zero, new AttachNodeDefinition[0], modules) });
            TestSimulation sim = TestSimulation.EarthWithoutAir(parts);
            var blueprint = new VehicleBlueprint("rig", new[] { new PartPlacement(1, "rig", -1, "", "", Vector3d.Zero, QuaternionD.Identity) }, new BlueprintStage[0]);
            VehicleState rig = sim.Spawn(blueprint, new Vector3d(TestBodies.EarthRadius + 400e3, 0, 0), new Vector3d(0, 7670, 0), QuaternionD.Identity, Situation.Coasting);
            rig.Commands.AttitudeMode = AttitudeMode.StabilityAssist;
            rig.Commands.DeadBand = theta;

            double impulse = 2 * 220 * 0.030, perAxis = impulse * impulse * arm / (4 * theta * 200 * 9.80665);
            Assert.That(perAxis / 3000 * 86400, Is.EqualTo(20.889).Within(5e-4), "review: 20.889 kg/d about pitch");
            double expected = perAxis * (1 / 3000.0 + 1 / 3000.0 + 1 / 2000.0);
            Assert.That(Rate(sim, rig), Is.EqualTo(expected).Within(1e-9 * expected), "ṁ = (nFt)²ℓ/(4Iθ I_sp,p g₀), summed over the axes");
            rig.Commands.DeadBand = 0.1 * Degree;
            Assert.That(Rate(sim, rig), Is.EqualTo(20 * expected).Within(1e-9 * 20 * expected), "the 1/θ law");
        }

        /// <summary>
        /// The capsule alone as flown by the rule (3.9 t, its own inertia and twelve-thruster ring) at the AUTO 2° coasting band, reported against
        /// the brief §5 table's ≈ 3.3 kg/h (whose ℓ and I carry U ±50 %; the closed form itself is asserted on a known rig above), and 0.1°
        /// twenty times as much (the 1/θ law).
        /// </summary>
        [Test]
        public void The_capsule_alone_holds_by_the_one_over_theta_law()
        {
            PartCatalog parts = TestLv9.Catalog();
            TestSimulation sim = TestSimulation.EarthWithoutAir(parts);
            VehicleState capsule = sim.Spawn(TestLv9.CapsuleStack(parts), new Vector3d(TestBodies.EarthRadius + 400e3, 0, 0), new Vector3d(0, 7670, 0),
                QuaternionD.Identity, Situation.Coasting);
            capsule.Commands.AttitudeMode = AttitudeMode.StabilityAssist;
            double auto = Rate(sim, capsule);
            TestContext.WriteLine($"capsule alone at 2°: {auto * 3600:F2} kg/h (brief §5 table ≈ 3.3 kg/h, U ±50 % on ℓ and I)");
            Assert.That(auto, Is.GreaterThan(0));
            sim.Inputs.Write(capsule.Id, default(ControlInput).WithDeadBand(0.1 * Degree));
            capsule.Commands.DeadBand = 0.1 * Degree;
            Assert.That(Rate(sim, capsule), Is.EqualTo(20 * auto).Within(1e-9).Percent, "the 1/θ law");
        }

        /// <summary>
        /// Brief §9: an empty host's thrusters give no torque; the capsule's thrusters are sealed (no torque, no draw) while it rides on the
        /// service stage, whatever the service's propellant (UX §17.1), and open once it flies alone.
        /// </summary>
        [Test]
        public void Empty_hosts_are_inert_and_the_capsule_is_sealed_until_separation()
        {
            PartCatalog parts = TestLv9.Catalog();
            TestSimulation sim = TestSimulation.EarthWithoutAir(parts);
            VehicleState stack = sim.Spawn(TestLv9.ReturnStack(parts), new Vector3d(TestBodies.EarthRadius + 400e3, 0, 0), new Vector3d(0, 7670, 0),
                QuaternionD.Identity, Situation.Coasting);
            MassProperties mass = sim.Mass.Get(stack);
            Assert.That(sim.Actuators.AvailableTorque(stack, in mass).Magnitude, Is.GreaterThan(0), "the service's quads");
            int capsule = stack.IndexOfPart(TestLv9.Capsule1);
            var thrusters = (AttitudeThrusterModuleDefinition)Find(parts.Get("capsule_2m5"));
            Assert.That(sim.Supply.CanFire(stack, capsule, thrusters), Is.False, "sealed while the service rides with it");

            foreach (PartState part in stack.Parts)
            {
                if (part.InstanceId != TestLv9.Service3)
                {
                    continue;
                }

                foreach (IPartModuleState module in part.Modules)
                {
                    if (module is TankModuleState tank && Holds(parts.Get(part.DefinitionId), part, tank))
                    {
                        tank.Amount = 0;
                    }
                }
            }

            stack.InvalidateMass();
            mass = sim.Mass.Get(stack);
            Assert.That(sim.Actuators.AvailableTorque(stack, in mass).Magnitude, Is.EqualTo(0), "the service empty: its quads inert; the capsule still sealed");

            VehicleState alone = sim.Spawn(TestLv9.CapsuleStack(parts), new Vector3d(TestBodies.EarthRadius + 400e3, 0, 0), new Vector3d(0, 7670, 0),
                QuaternionD.Identity, Situation.Coasting);
            mass = sim.Mass.Get(alone);
            Assert.That(sim.Actuators.AvailableTorque(alone, in mass).Magnitude, Is.GreaterThan(0), "open once alone");
        }

        static double Rate(TestSimulation sim, VehicleState vehicle)
        {
            double total = 0;
            foreach (HoldDraw draw in sim.HoldRule.Draws(vehicle))
            {
                total += draw.Rate;
            }

            return total;
        }

        static IPartModuleDefinition Find(PartDefinition part)
        {
            foreach (IPartModuleDefinition m in part.Modules)
            {
                if (m is AttitudeThrusterModuleDefinition)
                {
                    return m;
                }
            }

            return null;
        }

        static bool Holds(PartDefinition definition, PartState part, TankModuleState tank)
        {
            int index = part.Modules.IndexOf(tank);
            return definition.Modules[index] is TankModuleDefinition t && (t.Resource == TestSystems.Mmh || t.Resource == TestSystems.Nto);
        }
    }
}

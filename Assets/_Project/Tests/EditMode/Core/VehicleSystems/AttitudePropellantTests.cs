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
        /// Brief §5 table, as flown by the rule: the capsule alone (3.9 t, its own inertia and geometry) holding at the AUTO 2° coasting band burns
        /// ≈ 3.3 kg/h (the brief's inertias (U ±50 %)), and 0.1° twenty times as much (the 1/θ law).
        /// </summary>
        [Test]
        public void The_capsule_alone_holds_at_the_briefs_rate()
        {
            PartCatalog parts = TestLv9.Catalog();
            TestSimulation sim = TestSimulation.EarthWithoutAir(parts);
            VehicleState capsule = sim.Spawn(TestLv9.CapsuleStack(parts), new Vector3d(TestBodies.EarthRadius + 400e3, 0, 0), new Vector3d(0, 7670, 0),
                QuaternionD.Identity, Situation.Coasting);
            capsule.Commands.AttitudeMode = AttitudeMode.StabilityAssist;
            double auto = Rate(sim, capsule);
            TestContext.WriteLine($"capsule alone at 2°: {auto * 3600:F2} kg/h");
            // The rate goes as ℓ/I; the brief gives both (U ±50 %), so its 3.3 kg/h spans 3.3 × [0.5/1.5, 1.5/0.5] = 1.1 … 9.9 kg/h. Ours sits low:
            // the capsule's twelve thrusters on their ring have a shorter mean arm per contributing nozzle than the brief's 1.14 m (reported).
            Assert.That(auto * 3600, Is.InRange(3.3 / 3, 3.3 * 3), "brief §5: 3.3 kg/h within its stated uncertainty on ℓ and I");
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

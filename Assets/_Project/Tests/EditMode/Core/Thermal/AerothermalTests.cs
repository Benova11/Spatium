using NUnit.Framework;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Thermal;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.Thermal
{
    /// <summary>
    /// The aerothermal model (M5 brief §E, references §H): Sutton–Graves stagnation heating and Allen–Eggers deceleration on a ballistic
    /// entry through an exponential atmosphere; ablation as load over heat of ablation; the shield's two failure rules; the backshell
    /// burning when the capsule flies apex first.
    /// </summary>
    public sealed class AerothermalTests
    {
        const double G0 = PhysicalConstants.StandardGravity, Deg = MathD.DegreesToRadians;

        /// <summary>
        /// β 600 kg/m², V_E 7,000 m/s, γ −30°, H 7.2 km, ρ₀ 1.225, no gravity, flat: Allen–Eggers n_max = V²·sin|γ|/(2e·H·g₀) = 63.8 g at
        /// h* = H·ln(ρ₀H/(β sin|γ|)) = 24.34 km; Sutton–Graves on the same path q̇_max = k·√(ρ_q/R_n)·(V_E·e^(−1/6))³ = 4.27 MW/m² at
        /// 32.25 km (ρ_q = β sin|γ|/(3H), R_n 1 m). Tolerance 1 % (brief: with μ ≈ 0), altitudes ± 0.2 km.
        /// </summary>
        [Test]
        public void A_ballistic_entry_peaks_at_the_Allen_Eggers_and_Sutton_Graves_values()
        {
            const double speed = 7000, beta = 600, H = EntryTestWorld.ScaleHeight, rho0 = EntryTestWorld.SurfaceDensity;
            double gamma = -30 * Deg, sine = System.Math.Sin(-gamma);
            TestSimulation sim = EntryTestWorld.Create();
            var velocity = new Vector3d(speed * System.Math.Cos(gamma), 0, speed * System.Math.Sin(gamma));
            VehicleState probe = EntryTestWorld.Launch(sim, 90_000, velocity);
            sim.StepUntil(() => probe.Position.Z - EntryTestWorld.Radius < 5_000, 200_000);

            double expectedG = speed * speed * sine / (2 * System.Math.E * H * G0);
            double expectedAltitude = H * System.Math.Log(rho0 * H / (beta * sine));
            double rhoQ = beta * sine / (3 * H);
            double expectedFlux = SuttonGraves.EarthAir * System.Math.Sqrt(rhoQ / 1.0) * System.Math.Pow(speed * System.Math.Exp(-1.0 / 6.0), 3);
            double expectedFluxAltitude = H * System.Math.Log(rho0 / rhoQ);
            EntryRecord record = probe.Entry;
            TestContext.WriteLine($"peak {record.PeakAcceleration / G0:F3} g at {record.PeakAccelerationAltitude / 1000:F3} km (Allen–Eggers {expectedG:F3} g at {expectedAltitude / 1000:F3} km); " +
                                  $"flux {record.PeakFlux / 1e6:F4} MW/m² at {record.PeakFluxAltitude / 1000:F3} km (Sutton–Graves {expectedFlux / 1e6:F4} at {expectedFluxAltitude / 1000:F3} km)");

            Assert.That(expectedG, Is.EqualTo(63.8).Within(0.05), "the brief's reference");
            Assert.That(expectedFlux / 1e6, Is.EqualTo(4.27).Within(0.005), "the brief's reference");
            Assert.That(record.PeakAcceleration / G0, Is.EqualTo(expectedG).Within(1).Percent, "peak deceleration");
            Assert.That(record.PeakAccelerationAltitude, Is.EqualTo(expectedAltitude).Within(200), "its altitude");
            Assert.That(record.PeakFlux, Is.EqualTo(expectedFlux).Within(1).Percent, "peak stagnation flux");
            Assert.That(record.PeakFluxAltitude, Is.EqualTo(expectedFluxAltitude).Within(200), "its altitude");
        }

        /// <summary>
        /// Held at 50 km and 7 km/s (the thermal phase alone, so the flux is constant) for 2 s: the ablator burned is
        /// 0.5·q̇·A_wet·t/Q* with A_wet = 1.04·πr², to 1e-9 (brief §H "Ablation: constant q̇ for t").
        /// </summary>
        [Test]
        public void Ablation_takes_the_mean_flux_over_the_heat_of_ablation()
        {
            TestSimulation sim = EntryTestWorld.Create();
            VehicleState probe = EntryTestWorld.Launch(sim, 50_000, new Vector3d(7000, 0, 0));
            int steps = 100;
            for (int i = 0; i < steps; i++)
            {
                sim.Thermal.Step(sim.Universe, new StepContext(sim.Universe.Time, sim.Settings.FixedStep, i));
            }

            double rho = EntryTestWorld.SurfaceDensity * System.Math.Exp(-50_000 / EntryTestWorld.ScaleHeight);
            double flux = SuttonGraves.StagnationFlux(SuttonGraves.EarthAir, rho, 1.0, 7000);
            double area = HeatShieldModuleDefinition.DefaultWettedAreaFactor * System.Math.PI * EntryTestWorld.ProbeRadius * EntryTestWorld.ProbeRadius;
            double expected = HeatShieldModuleDefinition.DefaultMeanToStagnation * flux * area * steps * sim.Settings.FixedStep / 3e7;
            HeatShieldModuleState shield = Shield(probe);
            TestContext.WriteLine($"flux {flux / 1e6:F4} MW/m², burned {shield.AblatorUsed * 1000:F6} g, expected {expected * 1000:F6} g");
            Assert.That(shield.StagnationFlux, Is.EqualTo(flux).Within(1e-12).Percent);
            Assert.That(shield.AblatorUsed, Is.EqualTo(expected).Within(1e-7).Percent);
            Assert.That(Ablator(probe), Is.EqualTo(EntryTestWorld.ProbeAblator - expected).Within(1e-9), "taken from the shield's tank");
        }

        /// <summary>Over 5.7 MW/m² (11 km/s at 40 km: ≈ 16 MW/m²) the shield holds for its 1 s tolerance, then fails (rule ii).</summary>
        [Test]
        public void Over_its_flux_limit_for_more_than_a_second_the_shield_fails()
        {
            TestSimulation sim = EntryTestWorld.Create();
            VehicleState probe = EntryTestWorld.Launch(sim, 40_000, new Vector3d(11_000, 0, 0));
            double limit = 0.85 * PhysicalConstants.StefanBoltzmann * System.Math.Pow(3300, 4);
            Assert.That(limit / 1e6, Is.EqualTo(5.7).Within(0.05), "εσT⁴ at 3,300 K, ε 0.85 (brief §E)");
            int step = 0;
            for (; step < 49; step++)
            {
                sim.Thermal.Step(sim.Universe, new StepContext(sim.Universe.Time, sim.Settings.FixedStep, step));
            }

            Assert.That(Shield(probe).StagnationFlux, Is.GreaterThan(limit));
            Assert.That(probe.Situation, Is.EqualTo(Situation.Flying), "0.98 s over: still holding");
            for (; step < 52; step++)
            {
                sim.Thermal.Step(sim.Universe, new StepContext(sim.Universe.Time, sim.Settings.FixedStep, step));
            }

            Assert.That(probe.Situation, Is.EqualTo(Situation.Destroyed), "past 1 s: failed");
            Assert.That(sim.Events.Destroyed[0].Cause, Is.EqualTo(DestructionCause.HeatShieldOverload));
        }

        /// <summary>With its ablator gone the shield burns through (rule i): 10 g of ablator at a moderate flux.</summary>
        [Test]
        public void When_the_ablator_is_gone_the_shield_burns_through()
        {
            TestSimulation sim = EntryTestWorld.Create(EntryTestWorld.Probe(600, 3e7, 0.01));
            VehicleState probe = EntryTestWorld.Launch(sim, 50_000, new Vector3d(7000, 0, 0));
            for (int i = 0; i < 2000 && probe.Situation != Situation.Destroyed; i++)
            {
                sim.Thermal.Step(sim.Universe, new StepContext(sim.Universe.Time, sim.Settings.FixedStep, i));
            }

            Assert.That(probe.Situation, Is.EqualTo(Situation.Destroyed));
            Assert.That(sim.Events.Destroyed[0].Cause, Is.EqualTo(DestructionCause.HeatShieldBurnThrough));
        }

        /// <summary>
        /// The capsule apex first in a 10 km/s flow at 60 km (the phase alone, the flow held): nothing shades its backshell, which heats
        /// by the flat-face rule until the capsule passes 700 K and is destroyed (brief §E). Shield first in the same flow, the capsule
        /// sits in the shield's wake and stays at the air's temperature while the shield ablates.
        /// </summary>
        [Test]
        public void A_capsule_flying_backwards_burns_and_shield_first_it_does_not()
        {
            PartCatalog parts = TestLv9.Catalog();
            TestSimulation backwards = EntryTestWorld.Create(parts);
            TestSimulation forwards = EntryTestWorld.Create(parts);
            var velocity = new Vector3d(10_000, 0, 0);
            VehicleState apexFirst = backwards.Spawn(TestLv9.CapsuleStack(parts), new Vector3d(0, 0, EntryTestWorld.Radius + 60_000), velocity,
                QuaternionD.FromTo(Vector3d.UnitZ, velocity.Normalized), Situation.Flying);
            VehicleState shieldFirst = forwards.Spawn(TestLv9.CapsuleStack(parts), new Vector3d(0, 0, EntryTestWorld.Radius + 60_000), velocity,
                QuaternionD.FromTo(Vector3d.UnitZ, -velocity.Normalized), Situation.Flying);
            int capsule = apexFirst.IndexOfPart(TestLv9.Capsule1);
            int steps = 0;
            for (; steps < 30_000 && apexFirst.Situation != Situation.Destroyed; steps++)
            {
                backwards.Thermal.Step(backwards.Universe, new StepContext(backwards.Universe.Time, 0.02, steps));
                forwards.Thermal.Step(forwards.Universe, new StepContext(forwards.Universe.Time, 0.02, steps));
            }

            PartState protectedCapsule = shieldFirst.Parts[shieldFirst.IndexOfPart(TestLv9.Capsule1)];
            TestContext.WriteLine($"apex first: destroyed after {steps * 0.02:F0} s; shield first: capsule {protectedCapsule.Temperature:F1} K, ablator used {Shield(shieldFirst).AblatorUsed:F2} kg");
            Assert.That(apexFirst.Situation, Is.EqualTo(Situation.Destroyed), "the backshell burns");
            Assert.That(backwards.Events.Destroyed[0].Cause, Is.EqualTo(DestructionCause.Overheated));
            // S6 T6 (gate B8): the loss carries Core's cause — the shield's angle off the airflow at that step, 180 deg for the held attitude.
            Assert.That(backwards.Events.Destroyed[0].ShieldAngle, Is.EqualTo(System.Math.PI).Within(1e-6), "apex straight into the flow");
            Assert.That(backwards.Events.Destroyed[0].ApexFirst, Is.True, "entered apex-first");
            Assert.That(shieldFirst.Situation, Is.EqualTo(Situation.Flying));
            Assert.That(protectedCapsule.Temperature, Is.EqualTo(EntryTestWorld.Temperature).Within(1e-6), "in the wake");
            Assert.That(Shield(shieldFirst).AblatorUsed, Is.GreaterThan(0));
            Assert.That(capsule, Is.GreaterThanOrEqualTo(0));
        }

        static HeatShieldModuleState Shield(VehicleState vehicle)
        {
            foreach (PartState part in vehicle.Parts)
            {
                foreach (IPartModuleState module in part.Modules)
                {
                    if (module is HeatShieldModuleState shield)
                    {
                        return shield;
                    }
                }
            }

            return null;
        }

        static double Ablator(VehicleState vehicle)
        {
            foreach (PartState part in vehicle.Parts)
            {
                foreach (IPartModuleState module in part.Modules)
                {
                    if (module is TankModuleState tank)
                    {
                        return tank.Amount;
                    }
                }
            }

            return double.NaN;
        }
    }
}

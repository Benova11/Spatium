using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The unguided entry of the as-built capsule from a lunar return (M5 brief §D–§G, acceptance §H): the physics end to end — trim
    /// from the centre-of-mass offset, the entry attitude mode at a constant bank, Sutton–Graves heating and ablation, the barometric
    /// parachute rule, splashdown — and its off-nominal cases. EI at 121.9 km, 10.98 km/s inertial, heading north from the equator at
    /// 150° W. The guided program (a later task) is what the brief's guided numbers describe: here a constant bank is flown and the
    /// differences reported (the brief's own unguided figures: 65° at −6.5° gives 7.6 g at 2,700 km; −6.0° skips; −7.0° 11.7 g).
    /// </summary>
    [Category("LongRun")]
    public sealed class EntryMissionTests
    {
        const double Deg = MathD.DegreesToRadians, G0 = PhysicalConstants.StandardGravity, Speed = 10_980, Longitude = -150 * Deg;

        /// <summary>The constant bank flown: 65° (brief §D "Constant 65° bank, unguided"), the one the brief shows neither skipping nor over the limit at −6.5°.</summary>
        const double NominalBank = 65;

        static TestSimulation Earth(PartCatalog parts, SimulationSettings settings = null)
        {
            LongRunGate.RequireRequest();
            TestSimulation sim = settings == null ? TestSimulation.Earth(parts) : TestSimulation.Earth(parts, settings);
            sim.LandSea.Register(TestBodies.Earth, Ocean());
            return sim;
        }

        static EntryMission Fly(double gamma, double bank, PartCatalog parts = null, SimulationSettings settings = null)
        {
            parts = parts ?? TestLv9.Catalog();
            var mission = new EntryMission(Earth(parts, settings), TestLv9.CapsuleStack(parts), Speed, gamma * Deg, bank * Deg, Longitude).Fly();
            TestContext.WriteLine(mission.Report());
            return mission;
        }

        /// <summary>A mask that is all water: the splashdowns are in the open Pacific (the real mask is the unit tests').</summary>
        static LandSeaMask Ocean() => new LandSeaMask(8, 4, 67.5 * Deg, -157.5 * Deg, -45 * Deg, 45 * Deg, new byte[] { 0xFF, 0xFF, 0xFF, 0xFF });

        /// <summary>
        /// Nominal: γ −6.5°, 65° bank, against the astrodynamicist's independent reference (S5 T9, review A4/A7: planar 3-DOF, US76, β 611,
        /// L/D 0.327, R_n 3 m): peak 8.0 ± 0.3 g (7.99 g at 49.4 km); convective peak 2.78 MW/m² ± 5 % and load 27.1 kJ/cm² ± 5 %
        /// (Sutton–Graves); radiative ½ × Tauber–Sutton, peak 2.5 MW/m² and load 7.4 kJ/cm² ± 10 % (half the 5.0 / 14.8 of the full
        /// correlation on this north-heading entry); ablator 20–35 kg of 170; no shield failure; chutes by the barometric rule at 7 and
        /// 3 km; splashdown 8.5 ± 0.3 m/s in water.
        /// </summary>
        [Test]
        public void A_lunar_return_at_minus_6_5_degrees_splashes_down_within_the_acceptance()
        {
            EntryMission mission = Fly(-6.5, NominalBank);
            EntryRecord record = mission.Vehicle.Entry;
            HeatShieldModuleState shield = mission.Shield;
            TouchdownReport splash = mission.Vehicle.Touchdown.LastReport;

            Assert.That(mission.Vehicle.Situation, Is.EqualTo(Situation.Splashed));
            Assert.That(record.PeakAcceleration / G0, Is.EqualTo(8.0).Within(0.3), "peak g");
            Assert.That(record.PeakConvectiveFlux / 1e6, Is.EqualTo(2.78).Within(5).Percent, "peak convective flux, MW/m²");
            Assert.That((record.HeatLoad - record.RadiativeHeatLoad) / 1e7, Is.EqualTo(27.1).Within(5).Percent, "convective heat load, kJ/cm²");
            Assert.That(record.PeakRadiativeFlux / 1e6, Is.EqualTo(2.5).Within(10).Percent, "peak radiative flux, MW/m²");
            Assert.That(record.RadiativeHeatLoad / 1e7, Is.EqualTo(7.4).Within(10).Percent, "radiative heat load, kJ/cm²");
            Assert.That(shield, Is.Not.Null, "the shield stays on");
            Assert.That(shield.AblatorUsed, Is.InRange(20.0, 35.0), "ablator used, kg");
            Assert.That(mission.DrogueAltitude, Is.EqualTo(7000).Within(50), "drogues by the barometric rule");
            Assert.That(mission.MainAltitude, Is.EqualTo(3000).Within(50), "mains by the barometric rule");
            Assert.That(splash.Surface, Is.EqualTo(SurfaceKind.Water));
            Assert.That(splash.Outcome, Is.EqualTo(TouchdownOutcome.Landed), "within the splashdown limits");
            Assert.That(splash.SinkRate, Is.EqualTo(8.5).Within(0.3), "splashdown speed");
            Assert.That(mission.AngleOfAttackAt60, Is.EqualTo(TrimAngle()).Within(0.5 * Deg), "flies at the trim the offset sets");
            Assert.That(mission.BankAt60, Is.EqualTo(NominalBank * Deg).Within(2 * Deg), "holds the commanded bank");
        }

        /// <summary>The trim of the as-built capsule from the closed form z_cg = (R_s − x_cg)·k·tan α_t (brief §D).</summary>
        static double TrimAngle() => Spatium.Tests.EditMode.Core.Aerodynamics.CapsuleTrimTests.ClosedFormTrim(TestLv9.Catalog());

        /// <summary>γ −6.0° and −7.0° at the same constant bank (the brief's guided profile: 5.2 / 9.1 g; unguided: −6.0° skips, −7.0° 11.7 g).</summary>
        [Test]
        public void Shallower_and_steeper_returns_at_the_same_bank()
        {
            EntryMission shallow = Fly(-6.0, NominalBank);
            EntryMission steep = Fly(-7.0, NominalBank);
            TestContext.WriteLine($"−6.0°: {(shallow.SkippedOut ? "skipped out" : shallow.Vehicle.Situation.ToString())}, peak {shallow.Vehicle.Entry.PeakAcceleration / G0:F2} g; " +
                                  $"−7.0°: {steep.Vehicle.Situation}, peak {steep.Vehicle.Entry.PeakAcceleration / G0:F2} g");
            Assert.That(steep.Vehicle.Entry.PeakAcceleration, Is.GreaterThan(shallow.Vehicle.Entry.PeakAcceleration), "steeper is harder");
        }

        /// <summary>
        /// Ballistic, L/D 0 (brief §D ballistic fallback, "sigma spun or L/D 0"): the capsule without its lateral centre-of-mass offset
        /// flies at no angle of attack, β about 512 (C_D = C_A 1.55 at α 0). Asserted against the astrodynamicist's L/D-0 reference at
        /// α 0, 14.6 ± 0.5 g (S5 T9, review A7: the 14.1 g row is β 611, which this capsule at α 0 is not).
        /// </summary>
        [Test]
        public void A_ballistic_capsule_pulls_the_ballistic_peak()
        {
            EntryMission mission = Fly(-6.5, 0, Ballistic());
            Assert.That(mission.Vehicle.Entry.PeakAcceleration / G0, Is.EqualTo(14.6).Within(0.5));
        }

        /// <summary>
        /// Apex first and uncontrolled (brief §E "off-nominal attitude": no scripted failure): the apex is no heat shield — its face heats as a
        /// skin and the capsule burns up high in the entry (S5 T8: the vehicle-lost case of UX §12).
        /// </summary>
        [Test]
        public void A_capsule_entering_backwards_burns_up()
        {
            PartCatalog parts = TestLv9.Catalog();
            var mission = new EntryMission(Earth(parts), TestLv9.CapsuleStack(parts), Speed, -6.5 * Deg, NominalBank * Deg, Longitude);
            mission.Backwards();
            mission.Fly();
            TestContext.WriteLine(mission.Report());
            Assert.That(mission.Vehicle.Situation, Is.EqualTo(Situation.Destroyed));
            Assert.That(DestroyedBy(mission.Sim, DestructionCause.Overheated), Is.True, "burned up, not broken up");
            Assert.That(mission.Sim.Events.Destroyed.Exists(d => d.ApexFirst), Is.True, "Core names it apex-first (S6 T6, gate B8)");
        }

        /// <summary>
        /// Steep and lift down (−12°, bank 180°): the total stagnation flux (convective + radiative) passes the stock shield's qualified
        /// 10 MW/m² (Avcoat-class, S5 T9 review A5) for longer than its 1 s tolerance, and the shield fails by over-flux — then the bare
        /// capsule burns through (S5 T8: before, its whole 5-tonne lumped mass took the flux and it splashed down whole after 80 g). Its aft
        /// bulkhead heats as a skin (C = 18 kJ/(m²·K)): at q̇ ≥ 10 MW/m² it gains ≥ 555 K/s, so it passes the 700 K structure limit from the
        /// air's temperature (≈ 270 K) in under 0.8 s.
        /// </summary>
        [Test]
        public void A_too_steep_entry_loses_the_shield_and_then_the_capsule()
        {
            EntryMission mission = Fly(-12, 180);
            TestContext.WriteLine(mission.Report());
            Assert.That(mission.Shield, Is.Null, "the capsule has lost its shield");
            Assert.That(TimeDestroyedBy(mission.Sim, DestructionCause.HeatShieldOverload, out double shieldLost), Is.True, "the shield fails by over-flux");
            Assert.That(mission.Vehicle.Situation, Is.EqualTo(Situation.Destroyed), "no splashdown after the shield is gone");
            Assert.That(TimeDestroyedBy(mission.Sim, DestructionCause.Overheated, out double burnedThrough), Is.True, "the bare capsule burns through");
            Assert.That(burnedThrough - shieldLost, Is.InRange(0.0, 0.8), "within (700 − 270) K / (10 MW/m² / 18 kJ/(m²·K)) ≈ 0.8 s of the shield");
        }

        /// <summary>
        /// The return stage still attached (UX §8.2): the stack takes the flow on the service stage's base — no wake for the capsule, the
        /// chutes never arm (the shield stays covered) — and its exposed parts burn up (brief §E: R destroyed by part heating before 60 km).
        /// </summary>
        [Test]
        public void An_entry_with_the_return_stage_attached_burns_it_off()
        {
            PartCatalog parts = TestLv9.Catalog();
            // After TEI the return stage keeps its margin, about 0.45 t of 12.2 t (brief §J): 4 %.
            var mission = new EntryMission(Earth(parts), TestLv9.ReturnStack(parts), Speed, -6.5 * Deg, NominalBank * Deg, Longitude).Drained(0.04).Fly();
            TestContext.WriteLine(mission.Report());
            Assert.That(DestroyedBy(mission.Sim, DestructionCause.Overheated), Is.True, "a part burned up");
        }

        /// <summary>
        /// The nominal entry coming down on land (no sea registered): under the mains at ≈ 8.6 m/s, swinging a little, the capsule's own
        /// hull limits (hard above 4 m/s, destroyed above 9; brief §G) make it a hard landing — in one piece, settled.
        /// </summary>
        [Test]
        public void The_nominal_entry_coming_down_on_land_lands_hard_and_whole()
        {
            LongRunGate.RequireRequest();
            PartCatalog parts = TestLv9.Catalog();
            TestSimulation sim = TestSimulation.Earth(parts);
            var mission = new EntryMission(sim, TestLv9.CapsuleStack(parts), Speed, -6.5 * Deg, NominalBank * Deg, Longitude).Fly();
            TestContext.WriteLine(mission.Report());
            TouchdownReport touchdown = mission.Vehicle.Touchdown.LastReport;
            Assert.That(sim.Events.Broken, Is.Empty, "the stack holds");
            Assert.That(mission.Vehicle.Situation, Is.EqualTo(Situation.Landed));
            Assert.That(touchdown.Surface, Is.EqualTo(SurfaceKind.Land));
            Assert.That(touchdown.Outcome, Is.EqualTo(TouchdownOutcome.HardLanding));
        }

        /// <summary>The 50 Hz step at 11 km/s (brief §D numerics): the nominal entry at 0.02 s and at 0.01 s agree.</summary>
        [Test]
        public void The_fixed_step_is_valid_at_eleven_kilometres_a_second()
        {
            SimulationSettings half = new SimulationSettings(0.01, 24, new[] { 1.0, 2.0, 4.0 }, new[] { 10.0, 50.0, 100.0, 1000.0, 10000.0, 100000.0, 1000000.0 });
            EntryMission full = Fly(-6.5, NominalBank);
            EntryMission fine = Fly(-6.5, NominalBank, null, half);
            TestContext.WriteLine($"peak g {full.Vehicle.Entry.PeakAcceleration / G0:F4} / {fine.Vehicle.Entry.PeakAcceleration / G0:F4}; " +
                                  $"flux {full.Vehicle.Entry.PeakFlux / 1e6:F4} / {fine.Vehicle.Entry.PeakFlux / 1e6:F4} MW/m²; " +
                                  $"load {full.Vehicle.Entry.HeatLoad / 1e7:F3} / {fine.Vehicle.Entry.HeatLoad / 1e7:F3} kJ/cm²; range {full.Range / 1000:F2} / {fine.Range / 1000:F2} km");
            Assert.That(full.Vehicle.Entry.PeakAcceleration, Is.EqualTo(fine.Vehicle.Entry.PeakAcceleration).Within(1).Percent);
            Assert.That(full.Vehicle.Entry.PeakFlux, Is.EqualTo(fine.Vehicle.Entry.PeakFlux).Within(0.5).Percent);
            Assert.That(full.Vehicle.Entry.HeatLoad, Is.EqualTo(fine.Vehicle.Entry.HeatLoad).Within(0.5).Percent);
            Assert.That(full.Range, Is.EqualTo(fine.Range).Within(5000), "range within 5 km");
        }

        static bool TimeDestroyedBy(TestSimulation sim, DestructionCause cause, out double time)
        {
            foreach (VehicleDestroyed destroyed in sim.Events.Destroyed)
            {
                if (destroyed.Cause == cause)
                {
                    time = destroyed.Time;
                    return true;
                }
            }

            time = double.NaN;
            return false;
        }

        static bool DestroyedBy(TestSimulation sim, DestructionCause cause)
        {
            foreach (VehicleDestroyed destroyed in sim.Events.Destroyed)
            {
                if (destroyed.Cause == cause)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The LV-9 catalogue with the capsule's centre of mass on its axis (no lateral offset: no trim angle, no lift).</summary>
        static PartCatalog Ballistic()
        {
            var parts = new List<PartDefinition>();
            foreach (PartDefinition part in TestLv9.Catalog().Parts)
            {
                parts.Add(part.Id != "capsule_2m5" ? part : new PartDefinition(part.Id, part.Name, part.DryMass, part.Radius, part.Length,
                    new Vector3d(0, 0, part.CentreOfMassOffset.Z), part.AttachNodes, part.Modules, part.Aero, part.Structure, part.Thermal));
            }

            return new PartCatalog(parts);
        }
    }
}

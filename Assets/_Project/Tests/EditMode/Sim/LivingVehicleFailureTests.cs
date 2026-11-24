using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Mission;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The M6 brief's three failures a careless crew can fly (§8 "failure cases"; S6 T4), each on the reference mission with one change to
    /// the nominal procedure, failing when and why the brief says — the timings against its numbers, within its stated uncertainty, and the
    /// as-flown derivation where our mission differs from its assumptions (reported in the test output).
    /// </summary>
    [Category("LongRun")]
    public sealed class LivingVehicleFailureTests
    {
        const double Hour = 3600.0, Day = 86400.0, Degree = MathD.DegreesToRadians;

        [SetUp]
        public void OnlyWhenRequested() => LongRunGate.RequireRequest();

        /// <summary>
        /// Case 1, wings left stowed after TLI: the bus dies at 9.45 kWh × 0.95 / 1.6 kW = 5.61 h (brief: ≈ T+5 h 33 m); as flown the antenna is
        /// stowed until TLI's cut-off (1.48 kW until then), so t = t_TLI + (9.45 kWh − 1.48 kW·t_TLI/0.95)·0.95/1.6 kW. CO₂ removal stops with it,
        /// and the cabin (3 m³ free) reaches 8 kPa 4.7203 h later (≈ T+10.39 h; S6 review W2): crew lost, the mission ended with the chain bus dead (wings stowed) → removal
        /// stopped → crew lost. The stowed wings cannot deploy once the bus is dead.
        /// </summary>
        [Test]
        public void Wings_left_stowed_kill_the_bus_then_the_crew()
        {
            var m = new LunarMission();
            m.Procedure.WingsAfterTli = false;
            m.Procedure.StopAfterTli = true;
            m.Fly();
            double tli = m.Leg("TLI").End - m.LiftOff;
            m.CoastUntil(2 * Day, () => m.SystemEvents(VehicleSystemEventKind.CrewLost).Count > 0);
            TestContext.WriteLine(m.Log.ToString());
            foreach (VehicleSystemEvent e in m.Sim.Events.Systems)
            {
                if (e.Kind != VehicleSystemEventKind.SignalLost && e.Kind != VehicleSystemEventKind.SignalAcquired && e.Kind != VehicleSystemEventKind.EclipseEntered
                    && e.Kind != VehicleSystemEventKind.EclipseExited)
                {
                    TestContext.WriteLine($"  T+{(e.Time - m.LiftOff) / Hour:F3} h {e}");
                }
            }

            var dead = m.SystemEvents(VehicleSystemEventKind.BusDead);
            Assert.That(dead.Count, Is.EqualTo(1));
            double busDead = dead[0].Time - m.LiftOff, expected = tli + (9.45 - 1.48 * tli / Hour / 0.95) * 0.95 / 1.6 * Hour;
            TestContext.WriteLine($"TLI cut-off T+{tli / Hour:F3} h; bus dead T+{busDead / Hour:F3} h (as-flown derivation {expected / Hour:F3} h; brief 5.61 h)");
            Assert.That(busDead, Is.EqualTo(expected).Within(0.02 * Hour), "the as-flown derivation");
            Assert.That(busDead / Hour, Is.EqualTo(5.61).Within(0.15), "brief: ≈ 5.61 h (loads ±30 %)");
            Assert.That(dead[0].Cause, Is.EqualTo((int)PowerShortfall.WingsStowed));

            var lost = m.SystemEvents(VehicleSystemEventKind.CrewLost);
            Assert.That(lost.Count, Is.EqualTo(1), "crew lost");
            Assert.That((lost[0].Time - dead[0].Time) / Hour, Is.EqualTo(4.7203).Within(0.01), "review W2: CO2 8 kPa 4.72 h after removal stopped (3 m³)");
            Assert.That(lost[0].Cause, Is.EqualTo((int)CrewLossCause.CarbonDioxide));
            TestContext.WriteLine($"crew lost T+{(lost[0].Time - m.LiftOff) / Hour:F2} h (review W2 ≈ T+10.39 h)");

            MissionRecord record = m.Sim.Universe.Mission;
            Assert.That(record.TryGetFirst(MissionEventKind.CrewLost, out _), Is.True, "the mission ends: crew lost");
            Assert.That(record.EndTime, Is.EqualTo(lost[0].Time));
            var chain = record.EndCauseChain();
            Assert.That(chain.ConvertAll(e => e.Kind), Is.EqualTo(new[]
            {
                VehicleSystemEventKind.BusDead, VehicleSystemEventKind.CarbonDioxideRemovalStopped, VehicleSystemEventKind.CrewLost,
            }), "the end-cause chain");

            m.Appendages(Spatium.Core.Flight.DeployCommand.Deploy, Spatium.Core.Flight.DeployCommand.None);
            Assert.That(m.SystemEvents(VehicleSystemEventKind.BusRestored), Is.Empty, "a stowed wing cannot deploy on a dead bus");
        }

        /// <summary>
        /// Case 1, edge-on: the wings deployed after TLI but the vehicle held (stability assist) with the Sun along their booms — sin ψ ≈ 0, so they
        /// give nothing in full sunlight and the bus dies as if they were stowed (brief §8 case 1: ≈ 5.6 h; the Sun moves ≈ 1°/day, sin ψ stays
        /// ≈ 0.02), the cause "edge-on", the read-out's edge-on fact raised; CO₂ then kills the crew 4.72 h later (3 m³ cabin).
        /// </summary>
        [Test]
        public void Wings_edge_on_to_the_Sun_kill_the_bus_then_the_crew()
        {
            var m = new LunarMission();
            m.Procedure.StopAfterTli = true;
            m.Procedure.CoastHold = Spatium.Core.Flight.AttitudeMode.StabilityAssist;
            m.Fly();
            // The careless attitude: the booms (vehicle ±X) along the Sun line, held.
            VehicleState v = m.Vehicle;
            Vector3d sun = m.Sim.Sunlight.At(v.ReferenceBody, v.Position, m.Sim.Universe.Time).Direction;
            v.Attitude = (QuaternionD.FromTo(v.Attitude.Rotate(Vector3d.UnitX), sun) * v.Attitude).Normalized;
            v.AngularVelocity = Vector3d.Zero;
            v.Commands.HoldAttitude = v.Attitude;
            m.Appendages(Spatium.Core.Flight.DeployCommand.None, Spatium.Core.Flight.DeployCommand.None);
            m.Sim.Steps(2000);
            Assert.That(m.Sim.PowerReadouts.TryGet(v.Id, out Spatium.Core.Power.PowerReadout power), Is.True);
            Assert.That(power.InShadow || power.WingsEdgeOn, Is.True, "the read-out says: wings edge-on to the Sun");
            m.CoastUntil(2 * Day, () => m.SystemEvents(VehicleSystemEventKind.CrewLost).Count > 0);

            var dead = m.SystemEvents(VehicleSystemEventKind.BusDead);
            Assert.That(dead.Count, Is.EqualTo(1));
            double busDead = dead[0].Time - m.LiftOff;
            var lost = m.SystemEvents(VehicleSystemEventKind.CrewLost);
            TestContext.WriteLine($"edge-on: bus dead T+{busDead / Hour:F3} h (brief ≈ 5.61 h); crew lost T+{(lost[0].Time - m.LiftOff) / Hour:F2} h; " +
                                  $"edge-on events {m.SystemEvents(VehicleSystemEventKind.WingsEdgeOn).Count}");
            Assert.That(busDead / Hour, Is.EqualTo(5.61).Within(0.3), "brief: ≈ 5.6 h, as stowed");
            Assert.That(dead[0].Cause, Is.EqualTo((int)PowerShortfall.WingsEdgeOn));
            Assert.That(m.SystemEvents(VehicleSystemEventKind.WingsEdgeOn).Count, Is.GreaterThanOrEqualTo(1));
            Assert.That((lost[0].Time - dead[0].Time) / Hour, Is.EqualTo(4.7203).Within(0.01), "CO2 8 kPa 4.72 h after removal stopped (3 m³)");
        }

        /// <summary>
        /// Case 2, separating too early: the capsule alone draws 0.96 kW from 4.5 kWh × 0.9 × 0.95 = 3.85 kWh, 4.01 h. Dropped at EI − 4 h 30 m the
        /// bus dies ≈ 30 min before EI (brief: before EI − 4 h 00 m → dead before EI).
        /// </summary>
        [Test]
        public void Separating_four_and_a_half_hours_early_kills_the_capsule_before_entry()
        {
            var m = new LunarMission();
            m.Procedure.JettisonLead = 4.5 * Hour;
            m.FlyThereAndBack();
            TestContext.WriteLine(m.Log.ToString());
            var dead = m.SystemEvents(VehicleSystemEventKind.BusDead);
            Assert.That(dead.Count, Is.GreaterThanOrEqualTo(1));
            double endurance = 0.9 * 4.5 * 3.6e6 * 0.95 / 960;
            TestContext.WriteLine($"jettison {(m.JettisonTime - m.InterfaceTime) / Hour:F3} h from EI; bus dead {(dead[0].Time - m.InterfaceTime) / Hour:F3} h from EI " +
                                  $"(endurance {endurance / Hour:F3} h); entry {m.EntryOutcome}, peak {m.PeakG:F1} g");
            Assert.That(dead[0].Time - m.JettisonTime, Is.EqualTo(endurance).Within(60.0), "the capsule's 4.01 h on 0.96 kW");
            Assert.That(dead[0].Time, Is.LessThan(m.InterfaceTime), "bus dead before EI: no bank control");
            Assert.That(dead[0].Cause, Is.EqualTo((int)PowerShortfall.BatteryAlone));
        }

        /// <summary>
        /// Case 2b: dropped at EI − 2 h 30 m (after EI − 4 h, before EI − 1 h 50 m) the capsule enters powered but its battery does not last the
        /// 4 h recovery wait (brief: no 4 h recovery margin).
        /// </summary>
        [Test]
        public void Separating_two_and_a_half_hours_early_leaves_no_recovery_margin()
        {
            var m = new LunarMission();
            m.Procedure.JettisonLead = 2.5 * Hour;
            m.FlyThereAndBack();
            var dead = m.SystemEvents(VehicleSystemEventKind.BusDead);
            TestContext.WriteLine($"splash {m.SplashTime - m.InterfaceTime:F0} s after EI at {m.SplashStateOfCharge:P1}; bus dead " +
                                  (dead.Count > 0 ? $"{(dead[0].Time - m.SplashTime) / Hour:F2} h after splashdown" : "never"));
            Assert.That(m.SplashTime, Is.Not.NaN, "it enters and splashes down powered");
            Assert.That(dead.Count, Is.EqualTo(1));
            Assert.That(dead[0].Time, Is.GreaterThan(m.SplashTime).And.LessThan(m.SplashTime + LunarMission.RecoveryWait), "dead inside the 4 h recovery wait");
        }

        /// <summary>
        /// Case 3, a tight dead-band at warp: 0.1° on the return coast burns the brief's 212 kg/d (R + C, 11 t), emptying R's ≈ 340 kg ≈ 1.6 d into
        /// the 2.7 d coast. The rate goes as ℓ/I, both (U ±50 %) in the brief: R empties within R_TEI/(212 × 3) … R_TEI/(212 / 3) d of TEI. The capsule's
        /// RCS stays sealed (untouched) — UX §17.1.
        /// </summary>
        [Test]
        public void A_tight_dead_band_empties_the_return_stage_on_the_coast()
        {
            var m = new LunarMission();
            m.Procedure.ReturnDeadBand = 0.1 * Degree;
            m.FlyThereAndBack();
            TestContext.WriteLine(m.Log.ToString());
            var empty = m.Sim.Events.Systems.FindAll(e => e.Kind == VehicleSystemEventKind.RcsEmpty && e.Part == TestLv9.Service3);
            Assert.That(empty.Count, Is.EqualTo(1), "R's RCS empties");
            double sinceTei = (empty[0].Time - m.Leg("TEI").End) / Day, left = m.Leg("TEI").RcsR;
            TestContext.WriteLine($"R had {left:F1} kg at TEI; empty {sinceTei:F2} d after it ({left / sinceTei:F1} kg/d; brief 212 kg/d, ≈ 1.6 d)");
            Assert.That(sinceTei, Is.InRange(left / (212.0 * 3), left / (212.0 / 3)), "brief: 212 kg/d within its stated uncertainty");
            Assert.That(empty[0].Time, Is.LessThan(m.Leg("TEI").End + 2.7 * Day), "inside the coast");
            Assert.That(m.Leg("TEI").RcsC, Is.EqualTo(TestSystems.CapsuleRcs), "the capsule's RCS sealed, untouched");
        }
    }
}

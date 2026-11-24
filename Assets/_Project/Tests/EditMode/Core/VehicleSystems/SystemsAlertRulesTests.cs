using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Power;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;

namespace Spatium.Tests.EditMode.Core.VehicleSystems
{
    /// <summary>
    /// UX gate S6 blockers 2 and 3: the battery estimator around an entry (capsule alone: flight load to splashdown, recovered load after), the
    /// entry horizon (splashdown + the recovery wait from EI − 30 min), and the stowed-by-plan rule. Values are hand-computed from the stated
    /// capsule (4.5 kWh, floor 10 %, η 0.95; 960 W standing + 200 W entry in flight, 450 W recovered — LivingVehicleContent.Capsule) and the
    /// lunar timeline (entry 900 s, recovery wait 4 h).
    /// </summary>
    public sealed class SystemsAlertRulesTests
    {
        const double Capacity = 4.5 * 3.6e6, Floor = 0.10, Eta = 0.95;
        const double EntryLoad = 1160.0, StandingLoad = 960.0, RecoveredLoad = 450.0;
        const double EntryDuration = 900.0, RecoveryWait = 4 * 3600.0, Lead = 1800.0;
        const double G0 = PhysicalConstants.StandardGravity;

        [Test]
        public void NominalEntryStateIsNoPowerOrLiOHCaution()
        {
            // RT 32: SoC 91 % at EI − 2m 13s. Usable 0.81·C·η = 12 465 900 J; 1160 W to splash (1033 s) = 1 198 280 J; the rest at 450 W = 25 039.2 s.
            double now = 0, toInterface = 133.0;
            double horizon = EntryConsequenceHorizon.Of(now, toInterface, EntryDuration, RecoveryWait, Lead, double.NaN);
            double splash = EntryConsequenceHorizon.Splash(now, toInterface, EntryDuration);
            double emptyAt = CapsuleAloneForecast.EmptyAt(0.91, Floor, Capacity, Eta, now, splash, EntryLoad, RecoveredLoad);

            Assert.That(splash, Is.EqualTo(1033.0).Within(1e-9));
            Assert.That(horizon, Is.EqualTo(1033.0 + 14400.0).Within(1e-9), "splashdown + the 4 h recovery wait");
            Assert.That(emptyAt, Is.EqualTo(1033.0 + 25039.16).Within(1.0), "7.24 h: the summary's estimator (43 %-class after 4 h), not the walk's 2h 59m");
            Assert.That(EntryConsequenceHorizon.Relevant(emptyAt, horizon), Is.False, "no power caution");
            Assert.That(EntryConsequenceHorizon.Relevant(now + (23 * 3600 + 45 * 60), horizon), Is.False, "LiOH 23h 45m: no caution");

            // The walk's old figure (1160 W for ever: (0.81·C·η)/1160 = 10 746.5 s) would have been relevant — the contradiction RT 31–37 showed.
            Assert.That(EntryConsequenceHorizon.Relevant(now + 0.81 * Capacity * Eta / EntryLoad, horizon), Is.True);
        }

        [Test]
        public void OneEstimatorServesTheAlertAndTheSummary()
        {
            // The summary's "after the recovery wait" SoC is above the floor exactly when the alert's bus death comes after splash + the wait.
            double splash = 1033.0;
            double atSplash = CapsuleAloneForecast.StateOfChargeAfter(0.91, EntryLoad, splash, Capacity, Eta);
            double afterWait = CapsuleAloneForecast.StateOfChargeAfter(atSplash, RecoveredLoad, RecoveryWait, Capacity, Eta);
            double emptyAt = CapsuleAloneForecast.EmptyAt(0.91, Floor, Capacity, Eta, 0, splash, EntryLoad, RecoveredLoad);
            Assert.That(afterWait, Is.EqualTo(0.91 - 1198280.0 / Eta / Capacity - RecoveredLoad * RecoveryWait / Eta / Capacity).Within(1e-12));
            Assert.That(afterWait > Floor, Is.EqualTo(emptyAt > splash + RecoveryWait));
            // Drawn to the floor exactly at the bus death.
            double atDeath = CapsuleAloneForecast.StateOfChargeAfter(atSplash, RecoveredLoad, emptyAt - splash, Capacity, Eta);
            Assert.That(atDeath, Is.EqualTo(Floor).Within(1e-9));
        }

        [Test]
        public void EarlySeparationStillWarns()
        {
            // Separation at EI − 4.5 h at full charge on the 960 W flight load: 0.9·C·η / 960 = 14 428.1 s → the bus drops 0.49 h before EI.
            double interfaceAt = 16200.0;
            double horizon = EntryConsequenceHorizon.Of(0, interfaceAt, EntryDuration, RecoveryWait, Lead, double.NaN);
            double emptyAt = CapsuleAloneForecast.EmptyAt(1.0, Floor, Capacity, Eta, 0, interfaceAt + EntryDuration, StandingLoad, RecoveredLoad);

            Assert.That(emptyAt, Is.EqualTo(0.9 * Capacity * Eta / StandingLoad).Within(1e-6));
            Assert.That((interfaceAt - emptyAt) / 3600.0, Is.EqualTo(0.49).Within(0.01));
            Assert.That(double.IsPositiveInfinity(horizon), Is.True, "4.5 h out: before the entry's lead, no horizon");
            Assert.That(EntryConsequenceHorizon.Relevant(emptyAt, horizon), Is.True, "it posts");
            // And from inside the lead it is still before splashdown + the wait.
            double near = EntryConsequenceHorizon.Of(interfaceAt - 1000, 1000, EntryDuration, RecoveryWait, Lead, double.NaN);
            Assert.That(EntryConsequenceHorizon.Relevant(emptyAt, near), Is.True);
        }

        [Test]
        public void DownAfterEntryTheHorizonIsSplashPlusTheWait()
        {
            Assert.That(EntryConsequenceHorizon.Of(50000, double.NaN, EntryDuration, RecoveryWait, Lead, 40000), Is.EqualTo(40000 + RecoveryWait));
        }

        /// <summary>An ascent stage: 4000 kg lit, 2000 kg at burnout, v_e 3000 m/s, thrust 0.81 g on the burnout mass (RT 21's figure).</summary>
        static StageSummary[] Ascent(out double thrust)
        {
            thrust = 0.81 * G0 * 2000.0;
            double flow = thrust / 3000.0;
            return new[]
            {
                new StageSummary(10, "ascent", false, 1.0, 3000.0 * System.Math.Log(2.0), 2000.0 / flow, 3000.0, StageEngineCondition.Ready, -1,
                    thrust, flow, 4000.0, 2000.0, 2000.0),
            };
        }

        [Test]
        public void PeakAccelerationIsThrustOverTheLowestMass()
        {
            StageSummary[] stages = Ascent(out double thrust);
            Assert.That(WingsStowedRule.PeakAcceleration(stages, 1, double.PositiveInfinity, out double burn) / G0, Is.EqualTo(0.81).Within(1e-12));
            Assert.That(burn, Is.EqualTo(2000.0 / (thrust / 3000.0)).Within(1e-9));
            // A 1000 m/s burn ends at 4000·e^(−1/3) = 2866.06 kg.
            double end = 4000.0 * System.Math.Exp(-1000.0 / 3000.0);
            Assert.That(WingsStowedRule.PeakAcceleration(stages, 1, 1000.0, out double partial), Is.EqualTo(thrust / end).Within(1e-9));
            Assert.That(partial, Is.EqualTo((4000.0 - end) / (thrust / 3000.0)).Within(1e-9));
        }

        const double Limit = 0.5 * G0, Peak = 0.81 * G0;

        static StowedExpectation Expect(FlightProgramId program, double peak, double burn, bool live = true, bool landed = false,
            double stowedUntil = double.NaN, double nodeIgnition = double.NaN, double nodePeak = 0, double nodeBurn = 0) =>
            WingsStowedRule.Expect(new StowedInputs(program, live, landed, peak, burn, stowedUntil, nodeIgnition, nodePeak, nodeBurn, 0, 1800, Limit));

        [Test]
        public void StowedForAscentIsNeutralUnlessTheBusDropsBeforeThePhaseEndsPlusAnHour()
        {
            StowedExpectation ascent = Expect(FlightProgramId.Ascent, Peak, 300);
            Assert.That(ascent.Phase, Is.EqualTo(StowedPhase.Ascent));
            Assert.That(ascent.PhaseEnd, Is.EqualTo(300.0));
            Assert.That(WingsStowedRule.CautionWhileExpected(ascent, 5 * 3600 + 18 * 60, 3600), Is.False, "empty in 5h 18m: neutral row");
            Assert.That(WingsStowedRule.CautionWhileExpected(ascent, 3000, 3600), Is.True, "empty before cut-off + 1 h: caution");

            // After cut-off (nothing engaged, no burn ahead) nothing is expected: the ordinary rule posts at once (RT 19).
            Assert.That(Expect(FlightProgramId.None, Peak, 300).Expected, Is.False);
            // Under the limit the phase does not need them stowed.
            Assert.That(Expect(FlightProgramId.Ascent, 0.4 * G0, 300).Expected, Is.False);
        }

        [Test]
        public void ABurnWithinTheLookAheadPeakingAboveTheLimitNeedsThemStowed()
        {
            StowedExpectation burn = Expect(FlightProgramId.None, 0, 0, nodeIgnition: 1700, nodePeak: 0.6 * G0, nodeBurn: 120);
            Assert.That(burn.Phase, Is.EqualTo(StowedPhase.Burn));
            Assert.That(burn.PhaseEnd, Is.EqualTo(1820.0));
            Assert.That(Expect(FlightProgramId.None, 0, 0, nodeIgnition: 1900, nodePeak: 0.6 * G0, nodeBurn: 120).Expected, Is.False, "beyond 30 min");
            Assert.That(Expect(FlightProgramId.None, 0, 0, nodeIgnition: 1700, nodePeak: 0.3 * G0, nodeBurn: 120).Expected, Is.False, "under the limit");
        }

        /// <summary>
        /// UX gate S6 re-run C1 (RT 18 → 19/20): landed with the wings stowed and no lift-off within the 30 min look-ahead, stowed is not expected —
        /// the ordinary caution stands (`deploy them, stow before lift-off`); an engaged ASCENT (it lifts off on engagement) keeps it neutral; DESCENT
        /// in flight keeps it neutral; after TLI cut-off coasting, and on a nominal entry, nothing is expected (unchanged).
        /// </summary>
        [Test]
        public void LandedWithNoLiftOffAheadStowedIsNotExpected()
        {
            // RT 19: DESCENT finished (not live), ASCENT merely selected — landed.
            StowedExpectation surface = Expect(FlightProgramId.Descent, Peak, 300, live: false, landed: true);
            Assert.That(surface.Expected, Is.False, "landed, no lift-off ahead: the caution stands");
            Assert.That(surface.Landed, Is.True, "its words: stow before lift-off");
            Assert.That(Expect(FlightProgramId.Descent, Peak, 300, live: true, landed: true).Expected, Is.False, "a DESCENT on the ground is no phase");

            StowedExpectation liftOff = Expect(FlightProgramId.SurfaceAscent, 2.1 * G0, 420, landed: true);
            Assert.That(liftOff.Phase, Is.EqualTo(StowedPhase.Ascent), "ASCENT engaged on the surface: stowed expected (neutral)");
            Assert.That(liftOff.PhaseEnd, Is.EqualTo(420.0));
            Assert.That(Expect(FlightProgramId.None, Peak, 300, landed: true, nodeIgnition: 1700, nodePeak: 0.6 * G0, nodeBurn: 120).Phase,
                Is.EqualTo(StowedPhase.Burn), "a lift-off node within the look-ahead");
            Assert.That(Expect(FlightProgramId.None, Peak, 300, landed: true, nodeIgnition: 1900, nodePeak: 0.6 * G0, nodeBurn: 120).Expected,
                Is.False, "beyond the look-ahead");

            StowedExpectation descent = Expect(FlightProgramId.Descent, 0.6 * G0, 600);
            Assert.That(descent.Phase, Is.EqualTo(StowedPhase.Descent), "DESCENT flying: stowed expected (neutral)");
            Assert.That(descent.Landed, Is.False);

            // RT 09: after TLI cut-off, coasting (the planned span from lift-off ended with the TLI leg flown: NaN), nothing engaged.
            StowedExpectation coast = Expect(FlightProgramId.None, Peak, 300);
            Assert.That(coast.Expected || coast.Landed, Is.False, "coasting stowed: the ordinary caution, unchanged");
            // A nominal entry: nothing engaged that peaks above the limit, not landed — no stowed reason (its caution is the entry horizon's to drop).
            StowedExpectation entry = Expect(FlightProgramId.Entry, 0, 0);
            Assert.That(entry.Expected || entry.Landed, Is.False);
        }
    }
}

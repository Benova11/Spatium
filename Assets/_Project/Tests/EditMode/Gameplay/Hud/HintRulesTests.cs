using NUnit.Framework;
using Spatium.Gameplay.Hud;

namespace Spatium.Tests.EditMode.Gameplay.Hud
{
    /// <summary>
    /// The hint trigger table and its lifetime (UX return-and-entry §14; UX gate B2): each hint fires on its own event and on none of the
    /// wrong moments the gate saw — the drogue hint on the pad, 0.05 g at Earth lift-off and after a burn-up, the TEI hint on the TLI plan,
    /// the return-coast hint at the Moon's SOI on the way in, the first-landed hint two hours later — and clears after 20 s, at its
    /// phase's end or with the vehicle lost.
    /// </summary>
    public sealed class HintRulesTests
    {
        const float Lifetime = 20f;
        const double WarpLimit = 4;
        const double Day = 86400.0;

        static HintConditions Coasting() => new HintConditions
        {
            ReferenceBody = "Earth", NodeEntryBody = string.Empty, PathEntryBody = string.Empty, OrbitedBody = string.Empty,
            TimeToInterface = double.NaN, ReturnCoastAhead = 6 * 3600.0, WarpRate = 1,
            Systems = new HintSystemsState { ShadowBody = string.Empty, LosBehindBody = string.Empty },
        };

        static HintConditions Pad()
        {
            // At rest on the pad: 1 g sensed inside the interface, the chutes packed and inside their envelope (no airspeed) — the column is
            // not the entry column.
            HintConditions c = Coasting();
            c.OnPad = true;
            c.Captured = true;
            c.DrogueInEnvelope = true;
            return c;
        }

        static HintConditions EarthLiftOff()
        {
            HintConditions c = Coasting();
            c.Thrusting = true;
            c.Captured = true;
            c.DrogueInEnvelope = true;
            return c;
        }

        static HintConditions TliPlan()
        {
            // In the parking orbit, the free-return TLI node selected: its RESULT comes back into Earth's air.
            HintConditions c = Coasting();
            c.OrbitedBody = "Earth";
            c.NodeEntryBody = "Earth";
            c.CorridorShown = true;
            return c;
        }

        static HintConditions TeiPlan()
        {
            HintConditions c = Coasting();
            c.ReferenceBody = "Moon";
            c.OrbitedBody = "Moon";
            c.NodeEntryBody = "Earth";
            c.CorridorShown = true;
            return c;
        }

        static HintConditions MoonArrival()
        {
            // Into the Moon's SOI on the free return, before LOI: the path still enters Earth's air three days out.
            HintConditions c = Coasting();
            c.ReferenceBody = "Moon";
            c.OrbitedBody = "Earth";
            c.PathEntryBody = "Earth";
            c.TimeToInterface = 3 * Day;
            return c;
        }

        static HintConditions AfterTei()
        {
            HintConditions c = MoonArrival();
            c.OrbitedBody = "Moon";
            c.TimeToInterface = 2.5 * Day;
            return c;
        }

        static HintConditions Landed()
        {
            HintConditions c = Coasting();
            c.ReferenceBody = "Moon";
            c.OrbitedBody = "Moon";
            c.LandedAirless = true;
            return c;
        }

        static HintConditions Capture()
        {
            HintConditions c = Coasting();
            c.EntryRegime = true;
            c.Captured = true;
            c.PathEntryBody = "Earth";
            c.TimeToInterface = -60;
            return c;
        }

        static HintConditions BurnedUp()
        {
            HintConditions c = Capture();
            c.VehicleLost = true;
            c.SkipPredicted = true;
            c.DrogueInEnvelope = true;
            return c;
        }

        static HintConditions DrogueSafe()
        {
            HintConditions c = Capture();
            c.DrogueInEnvelope = true;
            return c;
        }

        static bool Fires(HintKind kind, HintConditions c) => HintRules.Of(kind).Trigger(c);

        [Test]
        public void Each_hint_fires_on_its_own_event()
        {
            HintConditions prep = Coasting();
            prep.PrepShown = true;
            HintConditions skip = Capture();
            skip.SkipPredicted = true;
            Assert.That(Fires(HintKind.Pad, Pad()), Is.True);
            Assert.That(Fires(HintKind.FirstLanded, Landed()), Is.True);
            Assert.That(Fires(HintKind.FirstReturnNode, TeiPlan()), Is.True, "the TEI node's RESULT: Moon → Earth");
            Assert.That(Fires(HintKind.FirstCorridorGauge, TeiPlan()), Is.True);
            Assert.That(Fires(HintKind.FirstReturnCoast, AfterTei()), Is.True, "Earth-bound after orbiting the Moon");
            Assert.That(Fires(HintKind.EntryPrep, prep), Is.True);
            Assert.That(Fires(HintKind.Capture, Capture()), Is.True, "0.05 g under the entry column");
            Assert.That(Fires(HintKind.SkipCue, skip), Is.True);
            Assert.That(Fires(HintKind.DrogueSafe, DrogueSafe()), Is.True);
        }

        [Test]
        public void No_hint_fires_at_the_wrong_moments_the_gate_saw()
        {
            Assert.That(Fires(HintKind.DrogueSafe, Pad()), Is.False, "drogue hint on the pad (00)");
            Assert.That(Fires(HintKind.Capture, Pad()), Is.False, "0.05 g standing on the pad");
            Assert.That(Fires(HintKind.Capture, EarthLiftOff()), Is.False, "0.05 g at Earth lift-off");
            Assert.That(Fires(HintKind.DrogueSafe, EarthLiftOff()), Is.False, "drogue at lift-off");
            Assert.That(Fires(HintKind.FirstReturnNode, TliPlan()), Is.False, "TEI hint on the TLI plan (06)");
            Assert.That(Fires(HintKind.FirstReturnCoast, MoonArrival()), Is.False, "return-coast hint at the Moon's SOI (12)");
            Assert.That(Fires(HintKind.FirstLanded, Pad()), Is.False, "first-landed on the Earth pad");

            // After a burn-up nothing starts, whatever the last frame's entry facts say (the scheduler's rule).
            var scheduler = new HintScheduler();
            HintConditions lost = BurnedUp();
            scheduler.Update(in lost, 0.02, 0.02, false, Lifetime, WarpLimit);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.None), "0.05 g / skip / drogue hint after a burn-up");
        }

        [Test]
        public void A_hint_clears_after_its_lifetime_even_while_its_phase_holds_and_never_returns()
        {
            var scheduler = new HintScheduler();
            HintConditions landed = Landed();
            scheduler.Update(in landed, 0.02, 0.02, false, Lifetime, WarpLimit);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.FirstLanded));
            Step(scheduler, landed, Lifetime - 1f);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.FirstLanded), "still up just before 20 s");
            Step(scheduler, landed, 2f);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.None), "gone 20 s later (the gate saw it 2 h on, 21–23)");
            Step(scheduler, landed, 60f);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.None), "once per save");
        }

        [Test]
        public void A_hint_clears_when_its_phase_ends_or_the_vehicle_is_lost()
        {
            var scheduler = new HintScheduler();
            HintConditions pad = Pad();
            scheduler.Update(in pad, 0.02, 0.02, false, Lifetime, WarpLimit);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.Pad));
            HintConditions lifted = EarthLiftOff();
            scheduler.Update(in lifted, 0.02, 0.02, false, Lifetime, WarpLimit);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.None), "the pad hint goes at lift-off");

            HintConditions capture = Capture();
            scheduler.Update(in capture, 0.02, 0.02, false, Lifetime, WarpLimit);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.Capture));
            HintConditions lost = BurnedUp();
            scheduler.Update(in lost, 0.02, 0.02, false, Lifetime, WarpLimit);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.None), "the vehicle lost clears it at once");
            scheduler.Update(in lost, 0.02, 0.02, true, Lifetime, WarpLimit);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.None), "and F1 does not bring it back");
        }

        [Test]
        public void A_warp_across_a_hints_moment_ends_it_and_no_hint_starts_above_4x()
        {
            // S6 T6 (gate B2 leftover): the lifetime runs on simulation time over the warp limit when that is faster — a rails jump or a
            // warp across the moment ends the hint; 20 s of reading only at ≤ 4×.
            var scheduler = new HintScheduler();
            HintConditions landed = Landed();
            scheduler.Update(in landed, 0.02, 0.02, false, Lifetime, WarpLimit);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.FirstLanded));
            scheduler.Update(in landed, 0.02, 3600, false, Lifetime, WarpLimit);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.None), "an hour of simulation in one frame (warp to the next event) ends it");

            var atFour = new HintScheduler();
            atFour.Update(in landed, 0.02, 0.08, false, Lifetime, WarpLimit);
            for (int i = 0; i < 38; i++)
            {
                atFour.Update(in landed, 0.5, 2.0, false, Lifetime, WarpLimit);
            }

            Assert.That(atFour.Current, Is.EqualTo(HintKind.FirstLanded), "19 s of reading at 4x");
            atFour.Update(in landed, 0.5, 2.0, false, Lifetime, WarpLimit);
            atFour.Update(in landed, 0.5, 2.0, false, Lifetime, WarpLimit);
            Assert.That(atFour.Current, Is.EqualTo(HintKind.None), "gone after 20 s at 4x");

            var warping = new HintScheduler();
            HintConditions fast = Landed();
            fast.WarpRate = 1000;
            warping.Update(in fast, 0.02, 20, false, Lifetime, WarpLimit);
            Assert.That(warping.Current, Is.EqualTo(HintKind.None), "no hint starts at 1 000x");
            fast.WarpRate = 1;
            warping.Update(in fast, 0.02, 0.02, false, Lifetime, WarpLimit);
            Assert.That(warping.Current, Is.EqualTo(HintKind.FirstLanded), "it waits for the warp to drop (once per flight, not lost)");
        }

        [Test]
        public void The_systems_hints_fire_on_their_facts_and_quote_the_body()
        {
            // Living vehicle §13 #1–#6.
            HintConditions coast = Coasting();
            coast.Systems.WingsStowedCoast = true;
            Assert.That(Fires(HintKind.WingsStowed, coast), Is.True);
            Assert.That(Fires(HintKind.WingsStowed, Pad()), Is.False, "never on the pad");

            var scheduler = new HintScheduler();
            HintConditions shadow = Coasting();
            shadow.Systems.ShadowBody = "Moon";
            scheduler.Update(in shadow, 0.02, 0.02, false, Lifetime, WarpLimit);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.FirstShadow));
            Assert.That(scheduler.Quote.Body, Is.EqualTo("Moon"), "the shadow's body named");
            HintConditions sunrise = Coasting();
            scheduler.Update(in sunrise, 0.02, 0.02, false, Lifetime, WarpLimit);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.None), "sunrise ends the shadow hint");

            HintConditions los = Coasting();
            los.Systems.LosBehindBody = "Moon";
            Assert.That(Fires(HintKind.FirstLosBehindBody, los), Is.True);
            HintConditions band = Coasting();
            band.Systems.DeadBandSet = true;
            Assert.That(Fires(HintKind.FirstDeadBand, band), Is.True);
            HintConditions scrubber = Coasting();
            scrubber.Systems.RemovalStopped = true;
            Assert.That(Fires(HintKind.CarbonDioxideRemovalStopped, scrubber), Is.True);
            HintConditions low = Landed();
            low.Systems.WingsUnderHalf = true;
            Assert.That(Fires(HintKind.LandedWingsLow, low), Is.True);
            HintConditions coastLow = Coasting();
            coastLow.Systems.WingsUnderHalf = true;
            Assert.That(Fires(HintKind.LandedWingsLow, coastLow), Is.False, "only landed");

            // #8: an armed jettison confirm the capsule's power verdict says is short of the recovery; it quotes the timeline's wait.
            HintConditions jettison = Coasting();
            jettison.Systems.EarlyJettisonArmed = true;
            jettison.Systems.RecoveryWait = 4 * 3600.0;
            Assert.That(Fires(HintKind.EarlyJettison, jettison), Is.True);
            Assert.That(HintRules.Of(HintKind.EarlyJettison).Quote(jettison).Value, Is.EqualTo(4 * 3600.0));

            // The numbers come from their homes through the quote: the dead-band costs, the CO2 rise.
            band.Systems.TightDeadBand = 0.1 * System.Math.PI / 180;
            band.Systems.CoastingDeadBand = 2.0 * System.Math.PI / 180;
            band.Systems.TightCostRatio = 20;
            HintQuote cost = HintRules.Of(HintKind.FirstDeadBand).Quote(band);
            Assert.That(cost.Value2, Is.EqualTo(20), "0.1 deg costs 20 times 2 deg (the limit cycle: rate ∝ 1/dead-band)");
            scrubber.Systems.CarbonDioxideRise = 0.6e3 / 3600.0;
            Assert.That(HintRules.Of(HintKind.CarbonDioxideRemovalStopped).Quote(scrubber).Value, Is.EqualTo(0.6e3 / 3600.0));
        }

        static void Step(HintScheduler scheduler, HintConditions c, float seconds)
        {
            for (float t = 0; t < seconds; t += 0.5f)
            {
                scheduler.Update(in c, 0.5, 0.5, false, Lifetime, WarpLimit);
            }
        }
    }
}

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
        const double Day = 86400.0;

        static HintConditions Coasting() => new HintConditions
        {
            ReferenceBody = "Earth", NodeEntryBody = string.Empty, PathEntryBody = string.Empty, OrbitedBody = string.Empty,
            TimeToInterface = double.NaN, ReturnCoastAhead = 6 * 3600.0,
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
            scheduler.Update(in lost, 0.02f, false, Lifetime);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.None), "0.05 g / skip / drogue hint after a burn-up");
        }

        [Test]
        public void A_hint_clears_after_its_lifetime_even_while_its_phase_holds_and_never_returns()
        {
            var scheduler = new HintScheduler();
            HintConditions landed = Landed();
            scheduler.Update(in landed, 0.02f, false, Lifetime);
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
            scheduler.Update(in pad, 0.02f, false, Lifetime);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.Pad));
            HintConditions lifted = EarthLiftOff();
            scheduler.Update(in lifted, 0.02f, false, Lifetime);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.None), "the pad hint goes at lift-off");

            HintConditions capture = Capture();
            scheduler.Update(in capture, 0.02f, false, Lifetime);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.Capture));
            HintConditions lost = BurnedUp();
            scheduler.Update(in lost, 0.02f, false, Lifetime);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.None), "the vehicle lost clears it at once");
            scheduler.Update(in lost, 0.02f, true, Lifetime);
            Assert.That(scheduler.Current, Is.EqualTo(HintKind.None), "and F1 does not bring it back");
        }

        static void Step(HintScheduler scheduler, HintConditions c, float seconds)
        {
            for (float t = 0; t < seconds; t += 0.5f)
            {
                scheduler.Update(in c, 0.5f, false, Lifetime);
            }
        }
    }
}

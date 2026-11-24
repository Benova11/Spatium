using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Planning;

namespace Spatium.Tests.EditMode.Core.Planning
{
    /// <summary>
    /// The HUD's <c>next:</c> line (UX gate B3; <see cref="NextEventLineRule"/>): each rule against its stated behaviour — no impact during a
    /// powered ascent or ASCENT, a splashdown estimate under canopy (height over sink rate), the entry interface instead of the periapsis
    /// inside the atmosphere, nothing between the interface and the chutes, and Core's event as it is otherwise.
    /// </summary>
    public sealed class NextEventLineRuleTests
    {
        const double Now = 1000.0;

        static NextEvent Event(NextEventKind kind, double inSeconds) => new NextEvent(kind, Now + inSeconds, Now + inSeconds, new BodyId("earth"), 0);

        static NextEventLine Select(NextEvent next, bool thrusting = false, bool ascent = false, bool touchdown = false, double interfaceIn = double.NaN,
            bool canopy = false, double height = double.NaN, double vs = double.NaN, bool has = true) =>
            NextEventLineRule.Select(new NextEventLineInputs(has, next, Now, thrusting, ascent, touchdown, interfaceIn, canopy, height, vs));

        [Test]
        public void An_impact_is_not_named_during_a_powered_climb_or_while_an_ascent_flies()
        {
            NextEvent impact = Event(NextEventKind.Impact, 120);
            Assert.That(Select(impact, thrusting: true).Kind, Is.EqualTo(NextEventLineKind.None), "thrust > 0: the conic's fall is not the flight's");
            Assert.That(Select(impact, ascent: true).Kind, Is.EqualTo(NextEventLineKind.None), "ASCENT flying, even between burns");
            Assert.That(Select(impact, ascent: true, touchdown: true).Kind, Is.EqualTo(NextEventLineKind.None), "nor a touchdown during an ascent");
            Assert.That(Select(impact, thrusting: true, touchdown: true).Kind, Is.EqualTo(NextEventLineKind.Touchdown), "a powered descent's touchdown est. (N6)");
            NextEventLine coasting = Select(impact);
            Assert.That(coasting.Kind, Is.EqualTo(NextEventLineKind.Impact), "coasting to the ground: the impact");
            Assert.That(coasting.TimeLeft, Is.EqualTo(120.0));
        }

        [Test]
        public void Under_canopy_the_line_is_the_splashdown_estimate_at_the_present_sink_rate()
        {
            // 215 m above the sea sinking at 8.6 m/s: 25 s (the review's `next: splashdown est. in 0m 25s`), whatever Core's conic says.
            NextEventLine line = Select(Event(NextEventKind.Impact, 3), canopy: true, height: 215.0, vs: -8.6, interfaceIn: -600);
            Assert.That(line.Kind, Is.EqualTo(NextEventLineKind.Splashdown));
            Assert.That(line.TimeLeft, Is.EqualTo(25.0).Within(1e-9));
            Assert.That(Select(Event(NextEventKind.Impact, 3), canopy: true, height: 215.0, vs: 0.4).Kind, Is.EqualTo(NextEventLineKind.None),
                "not sinking: no estimate");
        }

        [Test]
        public void Before_the_interface_the_line_names_the_entry_interface_not_the_periapsis_inside_the_air()
        {
            NextEventLine line = Select(Event(NextEventKind.Periapsis, 610), interfaceIn: 479);
            Assert.That(line.Kind, Is.EqualTo(NextEventLineKind.EntryInterface), "`next: entry interface in 7m 59s`, not `Pe (Earth)`");
            Assert.That(line.TimeLeft, Is.EqualTo(479.0));
            Assert.That(Select(Event(NextEventKind.Impact, 900), interfaceIn: 479).Kind, Is.EqualTo(NextEventLineKind.EntryInterface));
            Assert.That(Select(Event(NextEventKind.NodeIgnition, 300), interfaceIn: 479).Kind, Is.EqualTo(NextEventLineKind.Node),
                "a correction node before the interface stays the next event");
            Assert.That(Select(default, interfaceIn: 479, has: false).Kind, Is.EqualTo(NextEventLineKind.EntryInterface));
        }

        [Test]
        public void Between_the_interface_and_the_chutes_there_is_no_line()
        {
            Assert.That(Select(Event(NextEventKind.Impact, 400), interfaceIn: -30).Kind, Is.EqualTo(NextEventLineKind.None));
        }

        [Test]
        public void Otherwise_the_line_is_Cores_next_event()
        {
            Assert.That(Select(Event(NextEventKind.ReferenceChange, 5000)).Kind, Is.EqualTo(NextEventLineKind.ReferenceChange));
            Assert.That(Select(Event(NextEventKind.Periapsis, 5000)).Kind, Is.EqualTo(NextEventLineKind.Periapsis), "no entry on the path");
            Assert.That(Select(Event(NextEventKind.EngageBy, 50)).Kind, Is.EqualTo(NextEventLineKind.EngageBy));
            Assert.That(Select(default, has: false).Kind, Is.EqualTo(NextEventLineKind.None));
        }

        static NextEventLine Phase(NextEvent next, in PhaseAhead phase, bool ascent = false, double interfaceIn = double.NaN, bool canopy = false,
            double height = double.NaN, double vs = double.NaN, double stopIn = double.NaN, double losIn = double.NaN)
        {
            bool stop = !double.IsNaN(stopIn);
            var reason = new Spatium.Core.VehicleSystems.VehicleSystemEvent(Now + stopIn, new Spatium.Core.Vehicles.VehicleId(1),
                Spatium.Core.VehicleSystems.VehicleSystemEventKind.BusDead);
            var systems = new SystemsAhead(double.NaN, double.NaN, default, losIn, double.NaN, default, stop,
                new Spatium.Core.VehicleSystems.SystemStop(Now + stopIn, in reason));
            return NextEventLineRule.Select(new NextEventLineInputs(true, next, Now, true, ascent, false, interfaceIn, canopy, height, vs, systems, in phase));
        }

        [Test]
        public void By_phase_the_line_names_the_phase_end_and_the_stop_only_before_it_plus_the_grace()
        {
            // S6 UX gate SF4. ASCENT: orbit at the guidance's time-to-go (8m 20s); a battery stop 5 h out is beyond insertion + 1 h: no clause.
            NextEvent impact = Event(NextEventKind.Impact, 400);
            var ascent = new PhaseAhead(500.0, false, double.NaN, 80e3, false, 3600.0);
            NextEventLine orbit = Phase(impact, in ascent, ascent: true, stopIn: 5 * 3600.0, losIn: 60.0);
            Assert.That(orbit.Kind, Is.EqualTo(NextEventLineKind.Orbit), "a LOS earlier does not displace the phase line");
            Assert.That(orbit.TimeLeft, Is.EqualTo(500.0));
            Assert.That(orbit.HasStop, Is.False, "stop beyond phase end + 1 h");
            Assert.That(Phase(impact, in ascent, ascent: true, stopIn: 3000.0).HasStop, Is.True, "stop within phase end + 1 h rides along");

            // DESCENT in APPROACH: touchdown est. at the guidance's own time to touchdown (165 s), not height over sink rate (16.1 km / 33.1 m/s).
            var descent = new PhaseAhead(double.NaN, true, double.NaN, 13.9e3, false, 3600.0, touchdownIn: 165.0);
            NextEventLine touchdown = Phase(impact, in descent, height: 16100.0, vs: -33.1);
            Assert.That(touchdown.Kind, Is.EqualTo(NextEventLineKind.Touchdown));
            Assert.That(touchdown.TimeLeft, Is.EqualTo(165.0));

            // ENTRY past the interface, chutes packed: the first set's altitude, no time (re-run C2: RT 32 `drogue est. in 1m 31s` at 121.8 km).
            var entry = new PhaseAhead(double.NaN, false, 7300.0, 121.8e3, false, 3600.0);
            NextEventLine drogue = Phase(impact, in entry, interfaceIn: -300.0, height: 121.8e3, vs: -150.0);
            Assert.That(drogue.Kind, Is.EqualTo(NextEventLineKind.Drogue));
            Assert.That(drogue.HasAltitude, Is.True);
            Assert.That(drogue.Altitude, Is.EqualTo(7300.0));
            Assert.That(double.IsNaN(drogue.TimeLeft), Is.True, "no time the simulation does not believe");

            // Down after the entry: no line at all.
            var down = new PhaseAhead(double.NaN, false, double.NaN, 0.0, true, 3600.0);
            Assert.That(Phase(impact, in down, interfaceIn: -900.0, stopIn: 600.0, losIn: 30.0).Kind, Is.EqualTo(NextEventLineKind.None));
        }

        /// <summary>T19 SF2: disarmed chutes promise no deploy (armed x drogue/mains); T19 SF1: down after an entry names nothing, even with a stop pending.</summary>
        [Test]
        public void Disarmed_chutes_are_named_not_promised_and_down_after_an_entry_has_no_line()
        {
            NextEvent impact = Event(NextEventKind.Impact, 3);
            var drogueArmed = new PhaseAhead(double.NaN, false, 7000.0, 20e3, false, 3600.0, chutesArmed: true);
            var drogueOff = new PhaseAhead(double.NaN, false, 7000.0, 20e3, false, 3600.0, chutesArmed: false);
            Assert.That(Phase(impact, in drogueArmed, interfaceIn: -300.0, height: 20e3, vs: -150.0).Kind, Is.EqualTo(NextEventLineKind.Drogue));
            NextEventLine off = Phase(impact, in drogueOff, interfaceIn: -300.0, height: 20e3, vs: -150.0);
            Assert.That(off.Kind, Is.EqualTo(NextEventLineKind.ChutesDisarmed));
            Assert.That(off.HasAltitude, Is.False);

            var mainsArmed = new PhaseAhead(double.NaN, false, 3000.0, 6987.0, false, 3600.0, chutesArmed: true);
            var mainsOff = new PhaseAhead(double.NaN, false, 3000.0, 2500.0, false, 3600.0, chutesArmed: false);
            Assert.That(Phase(impact, in mainsArmed, interfaceIn: -600.0, canopy: true, height: 6987.0, vs: -50.0).Kind, Is.EqualTo(NextEventLineKind.Mains));
            Assert.That(Phase(impact, in mainsOff, interfaceIn: -600.0, canopy: true, height: 2500.0, vs: -50.0).Kind, Is.EqualTo(NextEventLineKind.ChutesDisarmed),
                "mains packed below their altitude, disarmed: still named");

            var splashed = new PhaseAhead(double.NaN, false, 7000.0, 0.0, true, 3600.0, chutesArmed: false);
            Assert.That(Phase(impact, in splashed, interfaceIn: -900.0, stopIn: 100.0).Kind, Is.EqualTo(NextEventLineKind.None));
            Assert.That(Phase(impact, in splashed, interfaceIn: -900.0, stopIn: 100.0).HasStop, Is.False);
        }

        /// <summary>Re-run C2 (b), (c): under the drogues the mains' altitude (RT 35, not `0m 45s`); under the mains the chute model's time.</summary>
        [Test]
        public void Under_canopy_the_line_names_the_mains_altitude_then_the_canopy_descent()
        {
            NextEvent impact = Event(NextEventKind.Impact, 3);
            var drogues = new PhaseAhead(double.NaN, false, 3000.0, 6987.0, false, 3600.0, canopyTimeToGround: 600.0);
            NextEventLine mains = Phase(impact, in drogues, interfaceIn: -600.0, canopy: true, height: 6987.0, vs: -150.0);
            Assert.That(mains.Kind, Is.EqualTo(NextEventLineKind.Mains));
            Assert.That(mains.Altitude, Is.EqualTo(3000.0));
            Assert.That(double.IsNaN(mains.TimeLeft), Is.True);

            var underMains = new PhaseAhead(double.NaN, false, double.NaN, 2500.0, false, 3600.0, canopyTimeToGround: 310.0);
            NextEventLine splash = Phase(impact, in underMains, interfaceIn: -600.0, canopy: true, height: 2500.0, vs: -30.0, losIn: 20.0);
            Assert.That(splash.Kind, Is.EqualTo(NextEventLineKind.Splashdown), "a LOS earlier does not displace it");
            Assert.That(splash.TimeLeft, Is.EqualTo(310.0), "the chute model's time, not 2500 / 30 = 83 s");
        }

        /// <summary>
        /// Re-run C2 (d) and RT 13, 16: DESCENT in BRAKING names the touchdown without a time and is not displaced by an eclipse; a planned burn
        /// executing names its cut-off (BURN's time left), not the entry interface it is about to remove; neither carries a stop hours away.
        /// </summary>
        [Test]
        public void Braking_and_burns_name_their_own_end_never_a_systems_event_or_a_far_stop()
        {
            NextEvent impact = Event(NextEventKind.Impact, 900);
            var braking = new PhaseAhead(double.NaN, true, double.NaN, 15e3, false, 3600.0);
            NextEventLine touchdown = Phase(impact, in braking, height: 16200.0, vs: 1.4, stopIn: 3 * 3600 + 50 * 60, losIn: 664.0);
            Assert.That(touchdown.Kind, Is.EqualTo(NextEventLineKind.Touchdown), "RT 16: not `eclipse in 11m 04s`");
            Assert.That(double.IsNaN(touchdown.TimeLeft), Is.True, "BRAKING: no time");
            Assert.That(touchdown.HasStop, Is.False, "battery empty in 3h 50m is the SYSTEMS row's");

            var loi = new PhaseAhead(double.NaN, false, double.NaN, 110e3, false, 3600.0, burning: true, burnTimeLeft: 252.0);
            NextEventLine cutOff = Phase(Event(NextEventKind.ReferenceChange, 5000), in loi, interfaceIn: 3 * 86400.0, stopIn: 5 * 3600 + 28 * 60);
            Assert.That(cutOff.Kind, Is.EqualTo(NextEventLineKind.CutOff), "RT 13: not `entry interface in 3d`");
            Assert.That(cutOff.TimeLeft, Is.EqualTo(252.0));
            Assert.That(cutOff.HasStop, Is.False, "5h 28m is beyond the cut-off + 1 h");
            Assert.That(Phase(impact, in loi, stopIn: 1800.0).HasStop, Is.True, "a stop before the cut-off + 1 h rides along");
        }

        /// <summary>Re-run N6 (RT 05, 07, 08, 27) and C1 (RT 19): on a coast the stop rides only before the next event + 1 h; landed it is the line.</summary>
        [Test]
        public void The_stop_clause_rides_only_before_the_planned_event_plus_the_grace_and_alone_when_landed()
        {
            var coast = new PhaseAhead(double.NaN, false, double.NaN, 200e3, false, 3600.0);
            NextEvent node = Event(NextEventKind.NodeIgnition, 40 * 60);
            Assert.That(Phase(node, in coast, stopIn: 5 * 3600 + 28 * 60).HasStop, Is.False, "LEO: node in 40m, battery 5h 28m");
            Assert.That(Phase(node, in coast, stopIn: 90 * 60).HasStop, Is.True, "90m < 40m + 1 h");
            NextEventLine eclipse = Phase(node, in coast, stopIn: 5 * 3600 + 28 * 60, losIn: 600.0);
            Assert.That(eclipse.Kind, Is.EqualTo(NextEventLineKind.SignalLoss));
            Assert.That(eclipse.HasStop, Is.False, "measured against the planned event (the node), not the LOS");

            var landed = new PhaseAhead(double.NaN, false, double.NaN, -1938.0, false, 3600.0, landed: true);
            NextEventLine surface = Phase(Event(NextEventKind.Periapsis, 600), in landed, stopIn: 2 * 3600 + 22 * 60);
            Assert.That(surface.Kind, Is.EqualTo(NextEventLineKind.None), "no event of its own on the surface");
            Assert.That(surface.HasStop, Is.True, "`stop: battery empty in 2h 22m` stays while landed");
        }
    }
}

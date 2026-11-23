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
    }
}

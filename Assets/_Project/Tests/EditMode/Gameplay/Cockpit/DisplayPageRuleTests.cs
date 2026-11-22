using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Gameplay.Cockpit;

namespace Spatium.Tests.EditMode.Gameplay.Cockpit
{
    /// <summary>
    /// The cockpit displays' one page-selection rule (return UX §11.2): pages by mission phase, no page keys; the entry pages show
    /// only once registered (a later task), until then each display keeps its flight page.
    /// </summary>
    public sealed class DisplayPageRuleTests
    {
        sealed class Pages : IDisplayPageSet
        {
            readonly HashSet<DisplayPageId> _ids;

            public Pages(params DisplayPageId[] ids)
            {
                _ids = new HashSet<DisplayPageId>(ids);
            }

            public bool Has(DisplayPageId page) => _ids.Contains(page);
        }

        static readonly Pages FlightOnly = new Pages(DisplayPageId.Orbit, DisplayPageId.Attitude, DisplayPageId.Telemetry);

        static readonly Pages WithEntry = new Pages(DisplayPageId.Orbit, DisplayPageId.Attitude, DisplayPageId.Telemetry, DisplayPageId.EntryCorridor,
            DisplayPageId.EntryBank, DisplayPageId.EntryTelemetry);

        [Test]
        public void In_flight_the_displays_show_orbit_attitude_and_telemetry()
        {
            Assert.That(DisplayPageRule.Select(DisplaySlot.Left, CockpitPhase.Flight, WithEntry), Is.EqualTo(DisplayPageId.Orbit));
            Assert.That(DisplayPageRule.Select(DisplaySlot.Centre, CockpitPhase.Flight, WithEntry), Is.EqualTo(DisplayPageId.Attitude));
            Assert.That(DisplayPageRule.Select(DisplaySlot.Right, CockpitPhase.Flight, WithEntry), Is.EqualTo(DisplayPageId.Telemetry));
        }

        [Test]
        public void In_entry_the_entry_pages_show_once_registered()
        {
            Assert.That(DisplayPageRule.Select(DisplaySlot.Left, CockpitPhase.Entry, WithEntry), Is.EqualTo(DisplayPageId.EntryCorridor));
            Assert.That(DisplayPageRule.Select(DisplaySlot.Centre, CockpitPhase.Entry, WithEntry), Is.EqualTo(DisplayPageId.EntryBank));
            Assert.That(DisplayPageRule.Select(DisplaySlot.Right, CockpitPhase.Entry, WithEntry), Is.EqualTo(DisplayPageId.EntryTelemetry));
        }

        [Test]
        public void Without_the_entry_pages_each_display_keeps_its_flight_page()
        {
            Assert.That(DisplayPageRule.Select(DisplaySlot.Left, CockpitPhase.Entry, FlightOnly), Is.EqualTo(DisplayPageId.Orbit));
            Assert.That(DisplayPageRule.Select(DisplaySlot.Centre, CockpitPhase.Entry, FlightOnly), Is.EqualTo(DisplayPageId.Attitude));
            Assert.That(DisplayPageRule.Select(DisplaySlot.Right, CockpitPhase.Entry, FlightOnly), Is.EqualTo(DisplayPageId.Telemetry));
        }

        [Test]
        public void Entry_is_falling_unpowered_through_air_after_launch()
        {
            Assert.That(DisplayPageRule.PhaseOf(false, true, 0.0, 0.0), Is.EqualTo(CockpitPhase.Flight), "on the pad");
            Assert.That(DisplayPageRule.PhaseOf(true, true, 450.0, 7.6e6), Is.EqualTo(CockpitPhase.Flight), "powered ascent");
            Assert.That(DisplayPageRule.PhaseOf(true, false, -2000.0, 0.0), Is.EqualTo(CockpitPhase.Flight), "coasting above the air");
            Assert.That(DisplayPageRule.PhaseOf(true, true, -1500.0, 0.0), Is.EqualTo(CockpitPhase.Entry), "falling through the air, unpowered");
            Assert.That(DisplayPageRule.PhaseOf(true, true, -1500.0, 2.0e5), Is.EqualTo(CockpitPhase.Flight), "a powered descent is not an entry");
        }

        [Test]
        public void Every_page_belongs_to_one_display()
        {
            Assert.That(DisplayPageRule.SlotOf(DisplayPageId.Orbit), Is.EqualTo(DisplaySlot.Left));
            Assert.That(DisplayPageRule.SlotOf(DisplayPageId.EntryCorridor), Is.EqualTo(DisplaySlot.Left));
            Assert.That(DisplayPageRule.SlotOf(DisplayPageId.Attitude), Is.EqualTo(DisplaySlot.Centre));
            Assert.That(DisplayPageRule.SlotOf(DisplayPageId.EntryBank), Is.EqualTo(DisplaySlot.Centre));
            Assert.That(DisplayPageRule.SlotOf(DisplayPageId.Telemetry), Is.EqualTo(DisplaySlot.Right));
            Assert.That(DisplayPageRule.SlotOf(DisplayPageId.EntryTelemetry), Is.EqualTo(DisplaySlot.Right));
        }
    }
}

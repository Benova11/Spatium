using NUnit.Framework;
using Spatium.Gameplay.Hud;

namespace Spatium.Tests.EditMode.Gameplay.Hud
{
    /// <summary>
    /// The entry regime (UX return-and-entry §9.1; S5 review bug): a crewed launcher carries a heat shield and chutes, so the regime must not
    /// take the pad or a powered ascent below the interface; it holds for an unpowered fall, from the prep window above the interface, and
    /// after a splash only when there was an entry.
    /// </summary>
    public sealed class EntryColumnRulesTests
    {
        const double Prep = 1800.0;

        [Test]
        public void The_pad_and_a_powered_ascent_are_not_an_entry()
        {
            Assert.That(EntryColumnRules.ShowsEntry(true, true, false, double.NaN, Prep, false, false, true), Is.False, "on the pad");
            bool climbing = EntryColumnRules.FallingUnpowered(true, 450.0, 7.6e6);
            Assert.That(EntryColumnRules.ShowsEntry(true, true, false, double.NaN, Prep, climbing, false, false), Is.False, "under thrust below EI");
        }

        [Test]
        public void An_entry_shows_from_the_prep_window_through_the_fall_to_the_splash()
        {
            Assert.That(EntryColumnRules.ShowsEntry(true, true, true, 600.0, Prep, false, false, false), Is.True, "EI in 10 min");
            Assert.That(EntryColumnRules.ShowsEntry(true, true, true, 7200.0, Prep, false, false, false), Is.False, "EI two hours out");
            bool falling = EntryColumnRules.FallingUnpowered(true, -200.0, 0.0);
            Assert.That(EntryColumnRules.ShowsEntry(true, true, false, double.NaN, Prep, falling, false, false), Is.True, "falling unpowered");
            Assert.That(EntryColumnRules.ShowsEntry(true, true, false, double.NaN, Prep, false, true, true), Is.True, "down after an entry");
        }
    }
}

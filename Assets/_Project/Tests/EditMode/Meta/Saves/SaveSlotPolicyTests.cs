using System;
using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Meta.Saves;

namespace Spatium.Tests.EditMode.Meta.Saves
{
    /// <summary>
    /// Which saves are kept (living-vehicle UX §11.2): per flight the newest two quicksaves, the launch autosave for the flight's life, the
    /// newest ten milestone and three periodic autosaves; named saves and other flights' saves never expire; a named save keeps its id.
    /// </summary>
    public sealed class SaveSlotPolicyTests
    {
        [Test]
        public void Rings_keep_their_newest_per_flight_and_never_touch_the_launch_named_or_other_flights_saves()
        {
            var policy = new SaveSlotPolicy();
            var entries = new List<SaveEntry>
            {
                Entry("launch", SaveSlotKind.Auto, AutosaveMoment.Launch, "f1", 0),
                Entry("named", SaveSlotKind.Named, AutosaveMoment.None, "f1", 1),
                Entry("other-quick", SaveSlotKind.Quick, AutosaveMoment.None, "f2", 2),
            };
            for (int i = 0; i < 4; i++) entries.Add(Entry("q" + i, SaveSlotKind.Quick, AutosaveMoment.None, "f1", 10 + i));
            for (int i = 0; i < 12; i++) entries.Add(Entry("m" + i, SaveSlotKind.Auto, AutosaveMoment.BeforeBurn, "f1", 30 + i));
            for (int i = 0; i < 5; i++) entries.Add(Entry("p" + i, SaveSlotKind.Auto, AutosaveMoment.Periodic, "f1", 60 + i));

            Assert.That(policy.Expired(entries.Find(e => e.SlotId == "q3"), entries), Is.EquivalentTo(new[] { "q0", "q1" }), "the newest and the previous quicksave");
            Assert.That(policy.Expired(entries.Find(e => e.SlotId == "m11"), entries), Is.EquivalentTo(new[] { "m0", "m1" }), "ten milestones");
            Assert.That(policy.Expired(entries.Find(e => e.SlotId == "p4"), entries), Is.EquivalentTo(new[] { "p0", "p1" }), "three periodic");
            Assert.That(policy.Expired(entries.Find(e => e.SlotId == "named"), entries), Is.Empty);

            entries.Add(Entry("launch2", SaveSlotKind.Auto, AutosaveMoment.Launch, "f1", 90));
            Assert.That(policy.Expired(entries[entries.Count - 1], entries), Is.EquivalentTo(new[] { "launch" }), "a second launch replaces the first");

            string id = policy.NewSlotId(SaveSlotKind.Named, "f1", "Before PDI!", DateTime.UtcNow, null);
            Assert.That(policy.NewSlotId(SaveSlotKind.Named, "f9", " Before PDI! ", DateTime.UtcNow.AddDays(1), null), Is.EqualTo(id), "same name, same slot");
            Assert.That(id, Does.Match("^[a-z0-9_-]+$"), "file-name safe");
            Assert.That(policy.IsValidName(new string('x', SaveSlotPolicy.MaxNameLength + 1)), Is.False);
        }

        static SaveEntry Entry(string id, SaveSlotKind kind, AutosaveMoment moment, string flight, int minute) =>
            new SaveEntry(id, new SaveHeader(SaveFormat.Version, "b", "p", "s", kind, id, flight, moment, new DateTime(2031, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(minute)),
                SaveSummary.Empty, SaveCompatibility.Identical);
    }
}

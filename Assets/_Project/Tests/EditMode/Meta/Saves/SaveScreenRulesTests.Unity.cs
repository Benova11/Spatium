using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Meta.Saves;

namespace Spatium.Tests.EditMode.Meta.Saves
{
    /// <summary>
    /// The save screens' rules (living-vehicle UX §11.2–§11.3, S6 T6b): the periodic autosave every 10 min of running wall time, never off
    /// rails; the list's situation from a save's summary; and an autosave's name carrying its node through a reload.
    /// </summary>
    public sealed class SaveScreenRulesTests
    {
        [Test]
        public void The_periodic_autosave_waits_ten_running_minutes_and_a_coast()
        {
            var schedule = new AutosaveSchedule();
            Assert.That(schedule.Tick(599, false, Situation.Coasting, false), Is.False, "under 10 min");
            Assert.That(schedule.Tick(300, true, Situation.Coasting, false), Is.False, "paused time does not count");
            Assert.That(schedule.Tick(2, false, Situation.Flying, false), Is.False, "due, but burning: wait");
            Assert.That(schedule.Tick(0.02, false, Situation.Coasting, false), Is.True, "the first coasting frame after");
            schedule.Saved();
            Assert.That(schedule.Tick(1, false, Situation.Coasting, false), Is.False, "the count restarts");

            Assert.That(schedule.Tick(598, false, Situation.Landed, false), Is.False);
            Assert.That(schedule.Tick(5, false, Situation.Landed, true), Is.False, "a quicksave meanwhile restarts the count");
        }

        [Test]
        public void The_situation_follows_the_summary()
        {
            var moon = new BodyId("Moon");
            Assert.That(Kind(Situation.Coasting, 108e3, 112e3), Is.EqualTo(SaveSituationKind.Orbit));
            Assert.That(Kind(Situation.Coasting, -40e3, 120e3), Is.EqualTo(SaveSituationKind.Suborbital));
            Assert.That(Kind(Situation.Coasting, 15e3, -2.1e8), Is.EqualTo(SaveSituationKind.Escape), "hyperbolic: no apoapsis");
            Assert.That(Kind(Situation.Flying, 15e3, 100e3), Is.EqualTo(SaveSituationKind.InFlight));
            Assert.That(Kind(Situation.Landed, double.NaN, double.NaN), Is.EqualTo(SaveSituationKind.Landed));
            Assert.That(SaveSituation.Of(SaveSummary.Empty), Is.EqualTo(SaveSituationKind.Unknown), "a damaged file's summary");

            SaveSituationKind Kind(Situation situation, double pe, double ap) =>
                SaveSituation.Of(new SaveSummary("LV-9", moon, situation, pe, ap, 2, 1000, 0));
        }

        sealed class TestBuild : Spatium.Services.Runtime.IBuildIdentity
        {
            public string Build => "test-build";
            public string Platform => "test-platform";
        }

        /// <summary>A real bug (S6 T6b): a newer file whose head this build reads was listed as identical, so LOAD offered it.</summary>
        [Test]
        public void A_newer_file_lists_as_a_newer_version()
        {
            var kit = new SaveTestKit(Spatium.Tests.EditMode.Core.Support.TestSimulation.EarthWithoutAir());
            kit.Sim.Spawn(Spatium.Tests.EditMode.Core.Support.TestParts.PodOnly(), new Spatium.Core.Math.Vector3d(7e6, 0, 0),
                new Spatium.Core.Math.Vector3d(0, 7546, 0), Spatium.Core.Math.QuaternionD.Identity, Situation.Coasting);
            string text = kit.Save();
            string newer = text.Replace("\"format_version\":" + SaveFormat.Version, "\"format_version\":" + (SaveFormat.Version + 1));
            var catalogue = new SaveCatalogue(null, kit.Codec, new TestBuild());
            SaveEntry listed = catalogue.EntryOf("n-newer", kit.Codec.ReadHeader(newer));
            Assert.That(listed.Compatibility, Is.EqualTo(SaveCompatibility.NewerBuild));
            Assert.That(listed.Loadable, Is.False);
            Assert.That(listed.Name, Is.EqualTo("quicksave"), "still listed by its head");
            Assert.That(catalogue.EntryOf("q", kit.Codec.ReadHeader(text)).Compatibility, Is.EqualTo(SaveCompatibility.Identical));
        }

        /// <summary>T19 SF3: the failed leave names the newest loadable save of any kind: a named save newer than the quicksave wins; damaged never.</summary>
        [Test]
        public void The_newest_loadable_save_includes_named_ones()
        {
            var catalogue = new SaveCatalogue(null, new SaveTestKit(Spatium.Tests.EditMode.Core.Support.TestSimulation.EarthWithoutAir()).Codec, new TestBuild());
            catalogue.Put(Entry("q", SaveSlotKind.Quick, "quicksave", 10, SaveCompatibility.Identical));
            catalogue.Put(Entry("n", SaveSlotKind.Named, "before the burn", 20, SaveCompatibility.Identical));
            catalogue.Put(Entry("d", SaveSlotKind.Named, "broken", 30, SaveCompatibility.Damaged));
            catalogue.Put(Entry("o", SaveSlotKind.Named, "other flight", 40, SaveCompatibility.Identical, "f2"));
            Assert.That(catalogue.TryGetNewestLoadable("f1", out SaveEntry newest), Is.True);
            Assert.That(newest.SlotId, Is.EqualTo("n"));
            Assert.That(catalogue.TryGetNewest("f1", out SaveEntry fKey) && fKey.SlotId == "q", Is.True, "F9 still skips named saves");

            static SaveEntry Entry(string slot, SaveSlotKind kind, string name, int minute, SaveCompatibility compatibility, string flight = "f1") =>
                new SaveEntry(slot, new SaveHeader(SaveFormat.Version, "b", "p", "s", kind, name, flight, AutosaveMoment.None,
                    new System.DateTime(2026, 1, 1, 0, minute, 0, System.DateTimeKind.Utc)), SaveSummary.Empty, compatibility);
        }

        [Test]
        public void An_autosave_name_carries_its_node()
        {
            string name = AutosaveMoments.Name(AutosaveMoments.MomentOf(CheckpointKind.BeforeBurn), 3);
            Assert.That(AutosaveMoments.IndexOf(name), Is.EqualTo(3));
            Assert.That(AutosaveMoments.IndexOf(AutosaveMoments.Name(AutosaveMoment.EntryPrep, -1)), Is.EqualTo(-1));
            Assert.That(AutosaveMoments.TryKindOf(AutosaveMoment.BurnDone, out CheckpointKind kind) && kind == CheckpointKind.BurnDone, Is.True);
            Assert.That(AutosaveMoments.TryKindOf(AutosaveMoment.Periodic, out _), Is.False, "the engine side's moments are no checkpoint");
        }
    }
}

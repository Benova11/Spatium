using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Meta.Saves;
using Spatium.Services.Runtime;
using Spatium.Services.Storage;
using Spatium.Services.Time;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Meta.Saves
{
    /// <summary>
    /// The save services wired as <c>SaveInstaller</c> wires them, around a pure simulation and an in-memory store (S6 T5), through their
    /// synchronous paths: a load swaps the state through the restore path, arrives paused, moves the restore counter and restores the
    /// engine-side sections; a refused load (content changed) replaces nothing; a checkpoint autosave is listed and restorable before its
    /// file is written. (Unity-only: the services reference UniTask.)
    /// </summary>
    public sealed class FlightSaveServicesTests
    {
        [Test]
        public void A_load_swaps_through_the_restore_path_arrives_paused_and_restores_sections()
        {
            var rig = new Rig(TestLv9.Catalog());
            string slot = rig.Store("quick", rig.Snapshots.Capture(SaveSlotKind.Quick, "quicksave", AutosaveMoment.None, rig.Sim.Coordinator.Carry));
            ulong saved = StateHash.Of(rig.Sim.Universe);
            rig.Section.Value = "after";
            rig.Sim.Steps(200);
            Assert.That(StateHash.Of(rig.Sim.Universe), Is.Not.EqualTo(saved));

            FlightLoadResult result = rig.Loader.Load(slot, ContentPolicy.RefuseChanged);

            Assert.That(result.Succeeded, Is.True, result.Failure + " " + result.ErrorField);
            Assert.That(StateHash.Of(rig.Sim.Universe), Is.EqualTo(saved), "the saved state is back");
            Assert.That(rig.Sim.Clock.RequestedWarpRate, Is.EqualTo(0), "a load arrives paused");
            Assert.That(rig.Sim.Restore.RestoreCount, Is.EqualTo(1), "presenters re-seed on the restore counter");
            Assert.That(rig.Section.Value, Is.EqualTo("before"), "the engine-side section travelled with the save");
            Assert.That(rig.Loader.LoadCount, Is.EqualTo(1));
        }

        [Test]
        public void A_refused_load_replaces_nothing()
        {
            var rig = new Rig(TestLv9.Catalog());
            FlightSaveDocument document = rig.Snapshots.Capture(SaveSlotKind.Named, "probe", AutosaveMoment.None, CoordinatorCarry.None);
            var altered = new List<ContentRecord>();
            foreach (ContentRecord record in document.Content.Records)
            {
                altered.Add(record.Kind == ContentManifest.Part && altered.TrueForAll(r => r.Kind != ContentManifest.Part)
                    ? new ContentRecord(record.Kind, record.Id, "0000000000000000") : record);
            }

            string slot = rig.Store("changed", new FlightSaveDocument(document.Header, document.Summary, new ContentManifest(altered), document.Carry, document.Roots,
                document.Sections));
            rig.Sim.Steps(50);
            ulong live = StateHash.Of(rig.Sim.Universe);

            FlightLoadResult refused = rig.Loader.Load(slot, ContentPolicy.RefuseChanged);
            Assert.That(refused.Failure, Is.EqualTo(LoadFailure.ContentChanged));
            StringAssert.StartsWith("part:", refused.ContentDetail);
            Assert.That(StateHash.Of(rig.Sim.Universe), Is.EqualTo(live), "nothing replaced");
            Assert.That(rig.Sim.Restore.RestoreCount, Is.Zero);

            Assert.That(rig.Loader.Load(slot, ContentPolicy.AcceptChanged).Succeeded, Is.True, "Load anyway");
            Assert.That(rig.Loader.Load("missing", ContentPolicy.AcceptChanged).Failure, Is.EqualTo(LoadFailure.NotFound));
        }

        [Test]
        public void A_checkpoint_autosave_is_listed_and_restorable_before_its_file_is_written()
        {
            var rig = new Rig(TestLv9.Catalog());
            ulong taken = StateHash.Of(rig.Sim.Universe);
            rig.Taker.Take(CheckpointKind.BeforeBurn, rig.Sim.Universe.Vehicles[0].ReferenceBody, 3);
            rig.Sim.Steps(100);

            Assert.That(rig.Checkpoints.Checkpoints.Count, Is.EqualTo(1));
            Assert.That(rig.Checkpoints.Checkpoints[0].Kind, Is.EqualTo(CheckpointKind.BeforeBurn));
            Assert.That(rig.Checkpoints.Restore(0), Is.True);
            Assert.That(StateHash.Of(rig.Sim.Universe), Is.EqualTo(taken));
            Assert.That(rig.Checkpoints.RestoreCount, Is.EqualTo(1));
        }

        /// <summary>The services as the installer wires them, over a LEO return stack and an in-memory store.</summary>
        sealed class Rig
        {
            public Rig(PartCatalog parts)
            {
                Sim = TestSimulation.EarthWithoutAir(parts);
                double r = Core.TestBodies.EarthRadius + 300e3;
                VehicleState stack = Sim.Spawn(TestLv9.ReturnStack(parts), new Spatium.Core.Math.Vector3d(r, 0, 0),
                    new Spatium.Core.Math.Vector3d(0, Math.Sqrt(Core.TestBodies.EarthMu / r), 0), Spatium.Core.Math.QuaternionD.Identity, Situation.Coasting);
                Sim.Universe.ActiveVehicleId = stack.Id;
                Sim.Steps(10);

                var shape = new StateShape();
                Codec = new FlightSaveCodec(shape, SaveMigrationTable.Default, new SaveSectionTypes(new[] { typeof(SectionValue) }));
                var content = new SaveContent(new SaveContentSources(parts, Sim.Catalog, new[] { new KeyValuePair<string, object>("simulation", (object)Sim.Settings) }),
                    new ContentHasher(new StateHasher(shape)));
                var build = new FixedBuild();
                var flight = new FlightIdentity(new FixedClock());
                var sections = new FlightSaveSections();
                sections.Register(Section);
                Snapshots = new FlightSnapshots(Sim.Universe, Sim.Restore, sections, Sim.Orbits, content, new SaveEnvironment(new FixedClock(), build, flight));
                var catalogue = new SaveCatalogue(Storage, Codec, build);
                Catalogue = catalogue;
                var writer = new SaveWriter(Codec, Storage, catalogue, new SaveSlotPolicy());
                Loader = new FlightLoader(Storage, Codec, content, new FlightSwap(Sim.Restore, Sim.Coordinator, Sim.Clock, sections, flight), catalogue);
                Taker = new AutosaveTaker(Snapshots, writer);
                Checkpoints = new AutosaveCheckpoints(Taker, Loader, catalogue, flight, Sim.Restore);
            }

            public TestSimulation Sim { get; }
            public FlightSaveCodec Codec { get; }
            public MemoryStorage Storage { get; } = new MemoryStorage();
            public ProbeSection Section { get; } = new ProbeSection();
            public FlightSnapshots Snapshots { get; }
            public SaveCatalogue Catalogue { get; }
            public FlightLoader Loader { get; }
            public AutosaveTaker Taker { get; }
            public AutosaveCheckpoints Checkpoints { get; }

            /// <summary>Encodes a document straight into the store and lists it (the writer's work, synchronously).</summary>
            public string Store(string slot, FlightSaveDocument document)
            {
                EncodedSave encoded = Codec.Encode(document);
                Storage.Files[slot] = encoded.Text;
                Catalogue.Put(new SaveEntry(slot, encoded.Header, document.Summary, SaveCompatibility.Identical));
                return slot;
            }
        }

        sealed class ProbeSection : IFlightSaveSection
        {
            public string Value = "before";

            public string Key => "probe";

            public object Capture() => new SectionValue { Text = Value };

            public void Restore(object value) => Value = ((SectionValue)value).Text;

            public void ResetToDefault() => Value = "default";
        }

        sealed class FixedBuild : IBuildIdentity
        {
            public string Build => "test+editor";
            public string Platform => "test";
        }

        sealed class FixedClock : IWallClock
        {
            public DateTime UtcNow => new DateTime(2031, 3, 20, 12, 0, 0, DateTimeKind.Utc);
        }

        sealed class MemoryStorage : ISaveStorage
        {
            public readonly Dictionary<string, string> Files = new Dictionary<string, string>();

            public bool TryRead(string slotId, out string content) => Files.TryGetValue(slotId, out content);

            public UniTask<bool> WriteAsync(string slotId, string content, CancellationToken cancellationToken)
            {
                Files[slotId] = content;
                return UniTask.FromResult(true);
            }

            public UniTask<string> ReadAsync(string slotId, CancellationToken cancellationToken) =>
                UniTask.FromResult(Files.TryGetValue(slotId, out string content) ? content : null);

            public UniTask<IReadOnlyList<KeyValuePair<string, string>>> ReadAllAsync(CancellationToken cancellationToken) =>
                UniTask.FromResult<IReadOnlyList<KeyValuePair<string, string>>>(new List<KeyValuePair<string, string>>(Files));

            public UniTask<bool> DeleteAsync(string slotId, CancellationToken cancellationToken) => UniTask.FromResult(Files.Remove(slotId));
        }
    }

    /// <summary>A section's value (plain data of Spatium's, as the codec requires).</summary>
    public sealed class SectionValue
    {
        public string Text;
    }
}

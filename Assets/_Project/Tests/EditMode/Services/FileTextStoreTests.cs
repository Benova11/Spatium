using System;
using System.IO;
using NUnit.Framework;
using Spatium.Services.Storage;

namespace Spatium.Tests.EditMode.Services
{
    /// <summary>
    /// Craft files on disk (UX §11) through the file-system wrapper, in a temporary folder: a round trip keeps the text exactly,
    /// and a write that fails — at the temporary file or at the final move — leaves the previous file whole and nothing partial.
    /// </summary>
    public sealed class FileTextStoreTests
    {
        const string Extension = ".craft.json";
        string _folder;
        FileTextStore _store;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "spatium-craft-test-" + Guid.NewGuid().ToString("N"));
            _store = new FileTextStore(_folder, Extension);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        [Test]
        public void A_written_craft_reads_back_identically_lists_by_id_replaces_and_deletes_with_its_thumbnail()
        {
            const string id = "6f1c2e0a-craft";
            const string text = "{\"format_version\":1,\"name\":\"LV-1 copy — ünïcode\",\"parts\":[]}";

            Assert.That(_store.Write(id, text), Is.True);
            Assert.That(_store.TryRead(id, out string read), Is.True);
            Assert.That(read, Is.EqualTo(text));
            Assert.That(_store.ListIds(), Is.EquivalentTo(new[] { id }));

            Assert.That(_store.Write(id, "{\"v\":2}"), Is.True);
            Assert.That(_store.TryRead(id, out read) && read == "{\"v\":2}", Is.True);

            Assert.That(_store.Write("other", "{}"), Is.True);

            File.WriteAllText(Path.Combine(_folder, id + ".png"), "thumbnail");
            Assert.That(_store.Delete(id), Is.True);
            Assert.That(File.Exists(Path.Combine(_folder, id + ".png")), Is.False);
            Assert.That(_store.TryRead(id, out _), Is.False);
            Assert.That(Directory.GetFiles(_folder), Has.Length.EqualTo(1));
        }

        [Test]
        public void A_write_that_fails_at_the_temporary_file_leaves_the_old_craft_whole_and_nothing_partial()
        {
            const string id = "craft";
            string path = Path.Combine(_folder, id + Extension);
            Assert.That(_store.Write(id, "old"), Is.True);

            // Simulated failure: the temporary file's path is taken by a folder, so writing it throws.
            Directory.CreateDirectory(path + FileTextStore.TemporarySuffix);
            Assert.That(_store.Write(id, "new, never complete"), Is.False);

            Assert.That(File.ReadAllText(path), Is.EqualTo("old"));
            Assert.That(_store.ListIds(), Is.EquivalentTo(new[] { id }));
        }

        [Test]
        public void A_write_that_fails_at_the_final_move_removes_its_temporary_file_and_leaves_no_craft()
        {
            const string id = "craft";
            string path = Path.Combine(_folder, id + Extension);

            // Simulated failure: the craft's own path is taken by a folder, so the move over it throws.
            Directory.CreateDirectory(path);
            Assert.That(_store.Write(id, "text"), Is.False);

            Assert.That(File.Exists(path + FileTextStore.TemporarySuffix), Is.False);
            Assert.That(File.Exists(path), Is.False);
        }

        [Test]
        public void Deleting_a_craft_leaves_another_whose_name_starts_with_its_id()
        {
            Assert.That(_store.Write("a", "{}"), Is.True);
            // "a.b" cannot be written through the store (ids have no dot) but may lie in the folder; it is not a's sidecar.
            string other = Path.Combine(_folder, "a.b" + Extension);
            File.WriteAllText(other, "{}");
            File.WriteAllText(Path.Combine(_folder, "a.png"), "thumbnail");

            Assert.That(_store.Delete("a"), Is.True);

            Assert.That(File.Exists(other), Is.True, "a.b's file stays");
            Assert.That(File.Exists(Path.Combine(_folder, "a.png")), Is.False, "a's thumbnail goes");
            Assert.That(_store.Write("a.b", "x"), Is.False, "ids with a dot are refused");
        }

        [Test]
        public void An_id_that_would_leave_the_folder_is_refused()
        {
            Assert.That(_store.Write("../escape", "x"), Is.False);
            Assert.That(_store.Write("a/b", "x"), Is.False);
            Assert.That(Directory.Exists(_folder) && Directory.GetFiles(_folder).Length > 0, Is.False);
        }
    }
}

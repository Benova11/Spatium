using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Spatium.Meta.Settings;
using Spatium.Services.Settings;
using Spatium.Services.Storage;

namespace Spatium.Tests.EditMode.Meta
{
    /// <summary>
    /// The settings file (living-vehicle UX §12, S6 T6b): what the player set reads back from the file as set; a missing, damaged or newer
    /// file gives the defaults; a file the player edited keeps every readable field and clamps what is out of range.
    /// </summary>
    public sealed class UserSettingsStoreTests
    {
        [Test]
        public void Settings_written_read_back_as_set()
        {
            var files = new MemoryTextStore();
            var store = new UserSettingsStore(files, new QuietLog());
            store.SetHudScale(1.27);
            store.SetCockpitOverlay(OverlayChoice.None);
            store.SetReduceMotion(true);
            store.SetHighContrast(true);
            store.SetHints(false);
            store.SetQuality(QualityChoice.Low);
            store.SetMasterVolume(0.5);
            store.SetEffectsVolume(0.25);
            store.SetAmbienceVolume(0);

            Assert.That(files.TryRead(UserSettingsStore.FileId, out string text), Is.True, "every change is written");
            var read = new UserSettingsStore(new MemoryTextStore(), new QuietLog());
            read.Read(text);
            Assert.That(read.HudScale, Is.EqualTo(1.3), "the HUD scale snaps to its 10 % step");
            Assert.That(read.CockpitOverlay, Is.EqualTo(OverlayChoice.None));
            Assert.That(read.ReduceMotion && read.HighContrast && !read.Hints, Is.True);
            Assert.That(read.Quality, Is.EqualTo(QualityChoice.Low));
            Assert.That(new[] { read.MasterVolume, read.EffectsVolume, read.AmbienceVolume }, Is.EqualTo(new[] { 0.5, 0.25, 0.0 }));

            read.Reset(SettingsSection.Audio);
            Assert.That(read.MasterVolume, Is.EqualTo(UserSettingsLimits.VolumeDefault), "a section resets alone");
            Assert.That(read.Quality, Is.EqualTo(QualityChoice.Low));
        }

        [TestCase(null, TestName = "Missing file gives the defaults")]
        [TestCase("{\"format\":1,\"display\":{\"hudScale\":1.2", TestName = "Damaged file gives the defaults")]
        [TestCase("{\"format\":99,\"display\":{\"hudScale\":1.2}}", TestName = "Newer format gives the defaults")]
        [TestCase("[1,2,3]", TestName = "Not a settings object gives the defaults")]
        [TestCase("{\"format\":\"x\",\"display\":{\"hudScale\":1.2}}", TestName = "A format of the wrong type gives the defaults")]
        [TestCase("{\"format\":{},\"display\":{\"hudScale\":1.2}}", TestName = "A format object gives the defaults")]
        public void Unusable_file_gives_the_defaults(string text)
        {
            var store = new UserSettingsStore(new MemoryTextStore(), new QuietLog());
            store.SetHudScale(1.5);
            store.Read(text);
            Assert.That(store.HudScale, Is.EqualTo(UserSettingsLimits.HudScaleDefault));
            Assert.That(store.CockpitOverlay, Is.EqualTo(UserSettingsLimits.CockpitOverlayDefault));
            Assert.That(store.Quality, Is.EqualTo(UserSettingsLimits.QualityDefault));
            Assert.That(store.Hints, Is.EqualTo(UserSettingsLimits.HintsDefault));
        }

        [Test]
        public void An_edited_file_keeps_what_it_can_and_clamps_the_rest()
        {
            var store = new UserSettingsStore(new MemoryTextStore(), new QuietLog());
            store.Read("{\"format\":1,\"display\":{\"hudScale\":9,\"cockpitOverlay\":\"Sideways\",\"reduceMotion\":true},"
                       + "\"graphics\":{\"quality\":\"Medium\"},\"audio\":{\"master\":-3,\"effects\":\"loud\"}}");
            Assert.That(store.HudScale, Is.EqualTo(UserSettingsLimits.HudScaleMax), "clamped");
            Assert.That(store.CockpitOverlay, Is.EqualTo(UserSettingsLimits.CockpitOverlayDefault), "an unknown choice: the default");
            Assert.That(store.ReduceMotion, Is.True);
            Assert.That(store.Quality, Is.EqualTo(QualityChoice.Medium));
            Assert.That(store.MasterVolume, Is.EqualTo(0.0), "clamped");
            Assert.That(store.EffectsVolume, Is.EqualTo(UserSettingsLimits.VolumeDefault), "not a number: the default");
        }

        sealed class QuietLog : Spatium.Services.Diagnostics.ILogService
        {
            public void Info(string source, string message) { }
            public void Warning(string source, string message) { }
            public void Error(string source, string message) { }
            public void Exception(string source, System.Exception exception) { }
        }

        /// <summary>Text documents in memory; writes complete at once.</summary>
        sealed class MemoryTextStore : ITextFileStore
        {
            readonly Dictionary<string, string> _files = new Dictionary<string, string>();

            public IReadOnlyList<string> ListIds() => new List<string>(_files.Keys);

            public bool TryRead(string id, out string content) => _files.TryGetValue(id, out content);

            public bool Write(string id, string content)
            {
                _files[id] = content;
                return true;
            }

            public bool Delete(string id) => _files.Remove(id);

            public UniTask<IReadOnlyList<string>> ListIdsAsync(CancellationToken cancellationToken) => UniTask.FromResult(ListIds());

            public UniTask<string> ReadAsync(string id, CancellationToken cancellationToken) => UniTask.FromResult(TryRead(id, out string text) ? text : null);

            public UniTask<bool> WriteAsync(string id, string content, CancellationToken cancellationToken) => UniTask.FromResult(Write(id, content));

            public UniTask<IReadOnlyList<KeyValuePair<string, string>>> ReadAllAsync(CancellationToken cancellationToken) =>
                UniTask.FromResult<IReadOnlyList<KeyValuePair<string, string>>>(new List<KeyValuePair<string, string>>(_files));

            public UniTask<bool> DeleteAsync(string id, CancellationToken cancellationToken) => UniTask.FromResult(Delete(id));
        }
    }
}

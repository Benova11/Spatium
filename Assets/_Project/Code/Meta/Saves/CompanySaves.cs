using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Simulation;
using Spatium.Services.Runtime;
using Spatium.Services.Storage;
using Spatium.Services.Time;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// A company save's constants (S8 T3). A company save is <b>its own kind</b>: the flight save's file format (one codec, one envelope,
    /// one allow-list of types) with no simulation roots — it carries only sections (the company year; the orbital asset registry) — kept
    /// beside the flight saves under another extension, so neither list ever shows the other's files. A watched flight is not saved
    /// mid-flight in the prototype: the company saves at its decisions and stops, and a flight resolves inside one command.
    /// </summary>
    public static class CompanySaveFormat
    {
        /// <summary>A company save file's extension (a flight save's is <see cref="SaveFormat.Extension"/>).</summary>
        public const string Extension = ".company.json";

        /// <summary>The prototype's one company save: written at every decision and stop, taken up by the title screen's Continue.</summary>
        public const string Slot = "company";

        /// <summary>What a company save's header carries where a flight save names its flight.</summary>
        public const string Flight = "company";
    }

    /// <summary>The company saves' folder as a dependency of its own (the flight saves' <see cref="ISaveStorage"/> is another folder view).</summary>
    public sealed class CompanySaveStore
    {
        public CompanySaveStore(ISaveStorage storage)
        {
            Storage = storage ?? throw new ArgumentNullException(nameof(storage));
        }

        public ISaveStorage Storage { get; }
    }

    /// <summary>A company save as the title screen lists it: its slot, the company's name and when it was saved. <see cref="None"/> when there is none.</summary>
    public sealed class CompanySaveEntry
    {
        public static readonly CompanySaveEntry None = new CompanySaveEntry(string.Empty, string.Empty, DateTime.MinValue);

        public CompanySaveEntry(string slotId, string name, DateTime savedUtc)
        {
            SlotId = slotId ?? string.Empty;
            Name = name ?? string.Empty;
            SavedUtc = savedUtc;
        }

        public bool Exists => SlotId.Length > 0;
        public string SlotId { get; }
        public string Name { get; }
        public DateTime SavedUtc { get; }
    }

    /// <summary>The company saves on disk, for the title screen's Continue (headers only; never a state).</summary>
    public interface ICompanySaveList
    {
        /// <summary>The newest company save this build can read; <see cref="CompanySaveEntry.None"/> when there is none.</summary>
        UniTask<CompanySaveEntry> NewestAsync(CancellationToken cancellationToken);
    }

    public sealed class CompanySaveList : ICompanySaveList
    {
        readonly IFlightSaveCodec _codec;
        readonly CompanySaveStore _store;

        public CompanySaveList(IFlightSaveCodec codec, CompanySaveStore store)
        {
            _codec = codec ?? throw new ArgumentNullException(nameof(codec));
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        public async UniTask<CompanySaveEntry> NewestAsync(CancellationToken cancellationToken)
        {
            IReadOnlyList<KeyValuePair<string, string>> files = await _store.Storage.ReadAllAsync(cancellationToken);
            return await UniTask.RunOnThreadPool(() => Newest(files), cancellationToken: cancellationToken);
        }

        CompanySaveEntry Newest(IReadOnlyList<KeyValuePair<string, string>> files)
        {
            CompanySaveEntry newest = CompanySaveEntry.None;
            foreach (KeyValuePair<string, string> file in files)
            {
                SaveDecodeResult head = _codec.ReadHeader(file.Value);
                if (!head.Succeeded || head.FileVersion > SaveFormat.Version || head.Document.Header.FlightId != CompanySaveFormat.Flight)
                {
                    continue;
                }

                SaveHeader header = head.Document.Header;
                if (!newest.Exists || header.SavedUtc > newest.SavedUtc)
                {
                    newest = new CompanySaveEntry(file.Key, header.Name, header.SavedUtc);
                }
            }

            return newest;
        }
    }

    /// <summary>The company year captured for a save (private copies of every section's data), to be written when the disk is free.</summary>
    public sealed class CompanySaveCapture
    {
        public CompanySaveCapture(FlightSaveDocument document)
        {
            Document = document ?? throw new ArgumentNullException(nameof(document));
        }

        public FlightSaveDocument Document { get; }
    }

    /// <summary>
    /// Saves and loads the company year (S8 T3) through the save stack's codec and the scope's sections
    /// (<see cref="IFlightSaveSections"/>: the company, the orbital assets). Capturing is synchronous on the main thread; encoding,
    /// decoding and the disk are off it. A load that fails — no file, a newer or damaged one, a section that refuses its value — is a
    /// typed result and leaves the year as it was.
    /// </summary>
    public interface ICompanySaves
    {
        /// <summary>The year as it stands now, under <paramref name="name"/> (the company's, for the title screen).</summary>
        CompanySaveCapture Capture(string name);

        /// <summary>Encodes and writes a capture to <paramref name="slotId"/>, replacing any; false when it could not be written.</summary>
        UniTask<bool> WriteAsync(string slotId, CompanySaveCapture capture, CancellationToken cancellationToken);

        /// <summary>Loads <paramref name="slotId"/> into the scope's sections; <see cref="LoadFailure.None"/> when it did.</summary>
        UniTask<LoadFailure> LoadAsync(string slotId, CancellationToken cancellationToken);
    }

    public sealed class CompanySaves : ICompanySaves
    {
        readonly IFlightSaveCodec _codec;
        readonly CompanySaveStore _store;
        readonly IFlightSaveSections _sections;
        readonly IWallClock _clock;
        readonly IBuildIdentity _build;

        public CompanySaves(IFlightSaveCodec codec, CompanySaveStore store, IFlightSaveSections sections, IWallClock clock, IBuildIdentity build)
        {
            _codec = codec ?? throw new ArgumentNullException(nameof(codec));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _sections = sections ?? throw new ArgumentNullException(nameof(sections));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _build = build ?? throw new ArgumentNullException(nameof(build));
        }

        public CompanySaveCapture Capture(string name)
        {
            var sections = new List<KeyValuePair<string, object>>(_sections.All.Count);
            foreach (IFlightSaveSection section in _sections.All)
            {
                sections.Add(new KeyValuePair<string, object>(section.Key, section.Capture()));
            }

            var header = new SaveHeader(SaveFormat.Version, _build.Build, _build.Platform, string.Empty, SaveSlotKind.Auto, name, CompanySaveFormat.Flight,
                AutosaveMoment.None, _clock.UtcNow);
            return new CompanySaveCapture(new FlightSaveDocument(header, SaveSummary.Empty, ContentManifest.Empty, CoordinatorCarry.None, Array.Empty<object>(), sections));
        }

        public async UniTask<bool> WriteAsync(string slotId, CompanySaveCapture capture, CancellationToken cancellationToken)
        {
            if (capture == null) throw new ArgumentNullException(nameof(capture));
            EncodedSave encoded;
            try
            {
                encoded = await UniTask.RunOnThreadPool(() => _codec.Encode(capture.Document), cancellationToken: cancellationToken);
            }
            catch (SaveFormatException)
            {
                return false;
            }

            return await _store.Storage.WriteAsync(slotId, encoded.Text, cancellationToken);
        }

        public async UniTask<LoadFailure> LoadAsync(string slotId, CancellationToken cancellationToken)
        {
            string text = await _store.Storage.ReadAsync(slotId, cancellationToken);
            if (text == null)
            {
                return LoadFailure.NotFound;
            }

            SaveDecodeResult decoded = await UniTask.RunOnThreadPool(() => _codec.Decode(text, Array.Empty<Type>()), cancellationToken: cancellationToken);
            if (!decoded.Succeeded)
            {
                return decoded.Failure;
            }

            // Every section is found before any is restored: a file that is not a whole company save changes nothing.
            IReadOnlyList<KeyValuePair<string, object>> saved = decoded.Document.Sections;
            if (decoded.Document.Header.FlightId != CompanySaveFormat.Flight || saved.Count == 0)
            {
                return LoadFailure.Corrupt;
            }

            try
            {
                foreach (IFlightSaveSection section in _sections.All)
                {
                    if (TryFind(saved, section.Key, out object value))
                    {
                        section.Restore(value);
                    }
                    else
                    {
                        section.ResetToDefault();
                    }
                }
            }
            catch (ArgumentException)
            {
                // A section refused its value (another scenario's year, a registry with a repeated id): made on other content.
                return LoadFailure.ContentChanged;
            }

            return LoadFailure.None;
        }

        static bool TryFind(IReadOnlyList<KeyValuePair<string, object>> saved, string key, out object value)
        {
            foreach (KeyValuePair<string, object> section in saved)
            {
                if (section.Key == key)
                {
                    value = section.Value;
                    return true;
                }
            }

            value = null;
            return false;
        }
    }
}

using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Spatium.Services.Commands;
using Spatium.Services.Diagnostics;
using Spatium.Services.Runtime;
using Spatium.Services.Settings;
using Spatium.Services.Storage;

namespace Spatium.Meta.Settings
{
    /// <summary>
    /// The player's settings (living-vehicle UX §12; S6 T6b), kept in one versioned JSON file (<see cref="FileId"/><c>.json</c>) in the settings
    /// folder through the text-store wrapper (atomic writes). Read once at boot (<see cref="LoadAsync"/>): a missing, unreadable or damaged
    /// file, or one written by a newer format, gives the defaults — every field it can read is kept, every field it cannot is its default, and
    /// a value outside its limits is clamped. Every change applies in memory at once (<see cref="Revision"/> moves) and is written off the
    /// main thread; writes coalesce (one in flight, the latest state after it). A quit waits for the pending write (<see cref="FinishAsync"/>,
    /// through the application's lifetime wrapper), so a setting changed just before QUIT is on disk. Main thread.
    /// </summary>
    public sealed class UserSettingsStore : IUserSettings, IUserSettingsWriter, IAsyncCommand, IQuitFinisher
    {
        /// <summary>The settings file's format version (written as <c>format</c>).</summary>
        public const int FormatVersion = 1;

        /// <summary>The settings file's id in its folder.</summary>
        public const string FileId = "settings";

        readonly ITextFileStore _store;
        readonly ILogService _log;
        bool _writing, _dirty;

        public UserSettingsStore(ITextFileStore store, ILogService log)
        {
            _store = store;
            _log = log;
            ApplyDefaults(SettingsSection.Display);
            ApplyDefaults(SettingsSection.Graphics);
            ApplyDefaults(SettingsSection.Audio);
        }

        public double HudScale { get; private set; }
        public OverlayChoice CockpitOverlay { get; private set; }
        public bool ReduceMotion { get; private set; }
        public bool HighContrast { get; private set; }
        public bool Hints { get; private set; }
        public QualityChoice Quality { get; private set; }
        public double MasterVolume { get; private set; }
        public double EffectsVolume { get; private set; }
        public double AmbienceVolume { get; private set; }
        public int Revision { get; private set; }
        public int HintResets { get; private set; }

        /// <summary>The boot step: reads the file (off the main thread) and takes what it can of it.</summary>
        public UniTask ExecuteAsync(CancellationToken cancellationToken = default) => LoadAsync(cancellationToken);

        public async UniTask LoadAsync(CancellationToken cancellationToken)
        {
            string text = await _store.ReadAsync(FileId, cancellationToken);
            Read(text);
        }

        /// <summary>Takes the settings in <paramref name="text"/> (a settings file's content; null when there is none). Defaults where it says nothing usable.</summary>
        public void Read(string text)
        {
            ApplyDefaults(SettingsSection.Display);
            ApplyDefaults(SettingsSection.Graphics);
            ApplyDefaults(SettingsSection.Audio);
            JObject root = Parse(text);
            int format = root?["format"] is JValue version && version.Type == JTokenType.Integer ? version.Value<int>() : 0;
            if (root != null && format >= 1 && format <= FormatVersion)
            {
                ReadDisplay(root["display"] as JObject);
                ReadGraphics(root["graphics"] as JObject);
                ReadAudio(root["audio"] as JObject);
            }

            Revision++;
        }

        /// <summary>The settings as the file stores them.</summary>
        public string Write()
        {
            var root = new JObject
            {
                ["format"] = FormatVersion,
                ["display"] = new JObject
                {
                    ["hudScale"] = HudScale, ["cockpitOverlay"] = CockpitOverlay.ToString(), ["reduceMotion"] = ReduceMotion, ["highContrast"] = HighContrast,
                    ["hints"] = Hints,
                },
                ["graphics"] = new JObject { ["quality"] = Quality.ToString() },
                ["audio"] = new JObject { ["master"] = MasterVolume, ["effects"] = EffectsVolume, ["ambience"] = AmbienceVolume },
            };
            return root.ToString(Formatting.Indented);
        }

        public void SetHudScale(double scale) => Change(() => HudScale = UserSettingsLimits.HudScale(scale));

        public void SetCockpitOverlay(OverlayChoice overlay) => Change(() => CockpitOverlay = overlay);

        public void SetReduceMotion(bool reduce) => Change(() => ReduceMotion = reduce);

        public void SetHighContrast(bool highContrast) => Change(() => HighContrast = highContrast);

        public void SetHints(bool shown) => Change(() => Hints = shown);

        public void ShowHintsAgain()
        {
            HintResets++;
            Revision++;
        }

        public void SetQuality(QualityChoice quality) => Change(() => Quality = quality);

        public void SetMasterVolume(double gain) => Change(() => MasterVolume = UserSettingsLimits.Volume(gain));

        public void SetEffectsVolume(double gain) => Change(() => EffectsVolume = UserSettingsLimits.Volume(gain));

        public void SetAmbienceVolume(double gain) => Change(() => AmbienceVolume = UserSettingsLimits.Volume(gain));

        public void Reset(SettingsSection section) => Change(() => ApplyDefaults(section));

        void ApplyDefaults(SettingsSection section)
        {
            switch (section)
            {
                case SettingsSection.Display:
                    HudScale = UserSettingsLimits.HudScaleDefault;
                    CockpitOverlay = UserSettingsLimits.CockpitOverlayDefault;
                    ReduceMotion = UserSettingsLimits.ReduceMotionDefault;
                    HighContrast = UserSettingsLimits.HighContrastDefault;
                    Hints = UserSettingsLimits.HintsDefault;
                    break;
                case SettingsSection.Graphics:
                    Quality = UserSettingsLimits.QualityDefault;
                    break;
                case SettingsSection.Audio:
                    MasterVolume = EffectsVolume = AmbienceVolume = UserSettingsLimits.VolumeDefault;
                    break;
            }
        }

        void ReadDisplay(JObject display)
        {
            if (display == null)
            {
                return;
            }

            HudScale = UserSettingsLimits.HudScale(Number(display, "hudScale", UserSettingsLimits.HudScaleDefault));
            CockpitOverlay = Choice(display, "cockpitOverlay", UserSettingsLimits.CockpitOverlayDefault);
            ReduceMotion = Flag(display, "reduceMotion", UserSettingsLimits.ReduceMotionDefault);
            HighContrast = Flag(display, "highContrast", UserSettingsLimits.HighContrastDefault);
            Hints = Flag(display, "hints", UserSettingsLimits.HintsDefault);
        }

        void ReadGraphics(JObject graphics)
        {
            if (graphics != null)
            {
                Quality = Choice(graphics, "quality", UserSettingsLimits.QualityDefault);
            }
        }

        void ReadAudio(JObject audio)
        {
            if (audio == null)
            {
                return;
            }

            MasterVolume = UserSettingsLimits.Volume(Number(audio, "master", UserSettingsLimits.VolumeDefault));
            EffectsVolume = UserSettingsLimits.Volume(Number(audio, "effects", UserSettingsLimits.VolumeDefault));
            AmbienceVolume = UserSettingsLimits.Volume(Number(audio, "ambience", UserSettingsLimits.VolumeDefault));
        }

        void Change(Action change)
        {
            change();
            Revision++;
            _dirty = true;
            Flush().Forget();
        }

        /// <summary>Writes the latest state; while a write is under way, the next waits for it and takes whatever changed meanwhile.</summary>
        async UniTaskVoid Flush()
        {
            if (_writing)
            {
                return;
            }

            _writing = true;
            try
            {
                while (_dirty)
                {
                    _dirty = false;
                    if (!await _store.WriteAsync(FileId, Write(), CancellationToken.None))
                    {
                        _log.Warning(nameof(UserSettingsStore), "The settings file could not be written; the settings apply for this run only.");
                    }
                }
            }
            finally
            {
                _writing = false;
            }
        }

        /// <summary>Completes once the latest settings are on disk (or their write failed); a change not yet written starts its write now.</summary>
        public async UniTask FinishAsync(CancellationToken cancellationToken)
        {
            while (_writing || _dirty)
            {
                if (!_writing)
                {
                    Flush().Forget();
                }

                await UniTask.Yield(cancellationToken);
            }
        }

        static JObject Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            try
            {
                return JToken.Parse(text) as JObject;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        static double Number(JObject owner, string key, double fallback) =>
            owner[key] is JValue value && (value.Type == JTokenType.Float || value.Type == JTokenType.Integer) ? value.Value<double>() : fallback;

        static bool Flag(JObject owner, string key, bool fallback) => owner[key] is JValue value && value.Type == JTokenType.Boolean ? value.Value<bool>() : fallback;

        static T Choice<T>(JObject owner, string key, T fallback) where T : struct =>
            owner[key] is JValue value && value.Type == JTokenType.String && Enum.TryParse(value.Value<string>(), false, out T parsed)
            && Enum.IsDefined(typeof(T), parsed) ? parsed : fallback;
    }
}

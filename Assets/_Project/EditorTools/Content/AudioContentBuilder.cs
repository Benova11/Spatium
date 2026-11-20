using Spatium.Gameplay.Audio;
using Spatium.Services.Audio;
using UnityEditor;
using UnityEngine;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// Seeds the audio content (rules §7, §9): the import settings of the synthesised clips (loops compressed in memory as Vorbis
    /// q0.7, one-shots decompressed on load), one <see cref="AudioCue"/> asset per clip, and the flight audio settings with
    /// those cues wired in. Creates what is missing; <c>-forceContent</c> rewrites the cues' numbers. Nothing here plays a sound.
    /// </summary>
    public static class AudioContentBuilder
    {
        const string ClipRoot = "Assets/_Project/Audio/Synth/";
        const string CueRoot = "Assets/_Project/ScriptableObjects/Audio/";
        public const string FlightAudioSettingsPath = "Assets/_Project/ScriptableObjects/Config/FlightAudioSettings.asset";

        /// <summary>One clip's seeded cue: base gain, pitch range, bus, loop flag, voice limit.</summary>
        readonly struct CueSeed
        {
            public CueSeed(string name, AudioBus bus, bool loop, float gain, float minPitch, float maxPitch, int maxVoices)
            {
                Name = name;
                Bus = bus;
                Loop = loop;
                Gain = gain;
                MinPitch = minPitch;
                MaxPitch = maxPitch;
                MaxVoices = maxVoices;
            }

            public string Name { get; }
            public AudioBus Bus { get; }
            public bool Loop { get; }
            public float Gain { get; }
            public float MinPitch { get; }
            public float MaxPitch { get; }
            public int MaxVoices { get; }
        }

        static readonly CueSeed[] Seeds =
        {
            new CueSeed("engine_booster_loop", AudioBus.World, true, 1.0f, 1f, 1f, 1),
            new CueSeed("engine_vacuum_loop", AudioBus.World, true, 1.0f, 1f, 1f, 1),
            new CueSeed("wind_loop", AudioBus.World, true, 0.8f, 1f, 1f, 1),
            new CueSeed("rcs_loop", AudioBus.World, true, 0.7f, 1f, 1f, 1),
            new CueSeed("cabin_loop", AudioBus.Cabin, true, 0.5f, 1f, 1f, 1),
            new CueSeed("ignition", AudioBus.World, false, 0.9f, 0.95f, 1.05f, 2),
            new CueSeed("stage_separation", AudioBus.World, false, 1.0f, 0.97f, 1.03f, 2),
            new CueSeed("ui_alert", AudioBus.Interface, false, 0.7f, 1f, 1f, 1),
            new CueSeed("ui_tick", AudioBus.Interface, false, 0.5f, 0.98f, 1.02f, 2),
        };

        [MenuItem("Spatium/Content/Build audio")]
        public static void Build()
        {
            foreach (CueSeed seed in Seeds)
            {
                ConfigureImport(ClipRoot + seed.Name + ".wav", seed.Loop);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            foreach (CueSeed seed in Seeds)
            {
                BuildCue(seed);
            }

            BuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[AudioContentBuilder] Audio content ready.");
        }

        static void ConfigureImport(string path, bool loop)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter
                ?? throw new System.InvalidOperationException($"Audio clip not found: {path}");
            var wanted = new AudioImporterSampleSettings
            {
                loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad,
                compressionFormat = AudioCompressionFormat.Vorbis,
                quality = 0.7f,
                sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate,
                preloadAudioData = true,
            };

            AudioImporterSampleSettings current = importer.defaultSampleSettings;
            bool changed = current.loadType != wanted.loadType || current.compressionFormat != wanted.compressionFormat
                || !Mathf.Approximately(current.quality, wanted.quality) || current.sampleRateSetting != wanted.sampleRateSetting
                || current.preloadAudioData != wanted.preloadAudioData || !importer.forceToMono || importer.loadInBackground;
            if (!changed)
            {
                return;
            }

            importer.defaultSampleSettings = wanted;
            importer.forceToMono = true;
            importer.loadInBackground = false;
            importer.SaveAndReimport();
        }

        static void BuildCue(CueSeed seed)
        {
            string path = CueRoot + seed.Name + ".asset";
            AudioCue cue = ContentUtil.LoadOrCreate<AudioCue>(path, out bool created);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipRoot + seed.Name + ".wav");
            if (!created && !ContentUtil.Force)
            {
                ContentUtil.Write(cue, ("_clip", clip));
                return;
            }

            ContentUtil.Write(cue,
                ("_clip", clip), ("_baseGain", seed.Gain), ("_bus", (int)seed.Bus), ("_loop", seed.Loop), ("_maxVoices", seed.MaxVoices));
            var serialized = new SerializedObject(cue);
            serialized.FindProperty("_pitchRange").vector2Value = new Vector2(seed.MinPitch, seed.MaxPitch);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildSettings()
        {
            FlightAudioSettings settings = ContentUtil.LoadOrCreate<FlightAudioSettings>(FlightAudioSettingsPath, out _);
            ContentUtil.Write(settings,
                ("_boosterLoop", Cue("engine_booster_loop")),
                ("_vacuumLoop", Cue("engine_vacuum_loop")),
                ("_windLoop", Cue("wind_loop")),
                ("_ignition", Cue("ignition")),
                ("_stageSeparation", Cue("stage_separation")),
                ("_alert", Cue("ui_alert")));
        }

        static AudioCue Cue(string name) => AssetDatabase.LoadAssetAtPath<AudioCue>(CueRoot + name + ".asset");
    }
}

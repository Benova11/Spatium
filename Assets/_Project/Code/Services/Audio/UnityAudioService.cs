using Spatium.Services.Runtime;
using UnityEngine;
using VContainer;

namespace Spatium.Services.Audio
{
    /// <summary>
    /// The scene's audio adapter (rules §10): pools of 2D <see cref="AudioSource"/>s created once, then handed out as one-shots and
    /// loop voices. It decides nothing about the mix — callers set level, pitch and filter — and does no 3D audio, because the scene
    /// is a floating-origin window. Allocation-free after start-up. The listener is silent whenever the player muted it or the
    /// runtime environment demands silence (headless runs, <c>-spatium-mute</c>, <c>SPATIUM_MUTE</c>) — the environment always
    /// wins; muting zeroes <see cref="AudioListener.volume"/> while voices keep running, so diagnostics still see the mix.
    /// </summary>
    public sealed class UnityAudioService : MonoBehaviour, IAudioService, IAudioDiagnostics
    {
        [SerializeField, Min(1)] int _oneShotVoices = 16;
        [SerializeField, Min(1)] int _loopVoices = 8;

        AudioSource[] _oneShotSources;
        AudioLowPassFilter[] _oneShotFilters;
        AudioCue[] _oneShotCues;
        LoopVoice[] _loops;
        readonly float[] _busGains = { 1f, 1f, 1f };
        int _activeLoops;
        bool _built;
        bool _userMuted;
        bool _environmentMuted;

        /// <summary>Container-built method injection: reads the environment's mute decision once.</summary>
        [Inject]
        void Construct(IRuntimeEnvironment environment)
        {
            Build();
            _environmentMuted = environment.AudioMuted;
            ApplyMute();
        }

        /// <summary>True when nothing reaches the speakers (the player's mute or the environment's).</summary>
        public bool Muted => _userMuted || _environmentMuted;

        public int ActiveLoopCount => _activeLoops;

        public void SetMasterMuted(bool muted)
        {
            _userMuted = muted;
            ApplyMute();
        }

        void ApplyMute()
        {
            AudioListener.volume = Muted ? 0f : 1f;
        }

        public void SetBusGain(AudioBus bus, float gain)
        {
            _busGains[(int)bus] = Mathf.Clamp01(gain);
            for (int i = 0; i < _loops.Length; i++)
            {
                if (_loops[i].InUse && _loops[i].Cue.Bus == bus)
                {
                    _loops[i].Apply();
                }
            }
        }

        public float GetBusGain(AudioBus bus) => _busGains[(int)bus];

        public AudioLoopInfo GetActiveLoop(int index)
        {
            for (int i = 0; i < _loops.Length; i++)
            {
                if (_loops[i].InUse && index-- == 0)
                {
                    return new AudioLoopInfo(_loops[i].Cue.name, _loops[i].EffectiveGain);
                }
            }

            return default;
        }

        public void PlayOneShot(AudioCue cue, float gain = 1f, float pitch = 1f, float lowPassHz = AudioCue.OpenLowPassHz)
        {
            if (cue == null || cue.Clip == null)
            {
                return;
            }

            int free = -1;
            int sameCue = 0;
            for (int i = 0; i < _oneShotSources.Length; i++)
            {
                if (_oneShotSources[i].isPlaying)
                {
                    if (_oneShotCues[i] == cue)
                    {
                        sameCue++;
                    }
                }
                else if (free < 0)
                {
                    free = i;
                }
            }

            if (free < 0 || sameCue >= cue.MaxVoices)
            {
                return;
            }

            // Pitch variation is presentation only and never feeds the simulation, so the engine's own random is fine here.
            float variation = Mathf.Approximately(cue.MinPitch, cue.MaxPitch) ? cue.MinPitch : Random.Range(cue.MinPitch, cue.MaxPitch);
            AudioSource source = _oneShotSources[free];
            AudioLowPassFilter filter = _oneShotFilters[free];
            bool open = lowPassHz >= AudioCue.OpenLowPassHz;
            filter.enabled = !open;
            if (!open)
            {
                filter.cutoffFrequency = Mathf.Max(lowPassHz, 10f);
            }

            _oneShotCues[free] = cue;
            source.clip = cue.Clip;
            source.loop = false;
            source.pitch = Mathf.Clamp(variation * pitch, 0.1f, 3f);
            source.volume = Mathf.Clamp01(gain * cue.BaseGain * _busGains[(int)cue.Bus]);
            source.Play();
        }

        public ILoopVoice AcquireLoop(AudioCue cue)
        {
            if (cue == null || cue.Clip == null)
            {
                return NullLoopVoice.Instance;
            }

            int sameCue = 0;
            LoopVoice free = null;
            for (int i = 0; i < _loops.Length; i++)
            {
                if (_loops[i].InUse)
                {
                    if (_loops[i].Cue == cue)
                    {
                        sameCue++;
                    }
                }
                else if (free == null)
                {
                    free = _loops[i];
                }
            }

            if (free == null || sameCue >= cue.MaxVoices)
            {
                return NullLoopVoice.Instance;
            }

            free.Begin(cue);
            _activeLoops++;
            return free;
        }

        internal float BusGain(AudioBus bus) => _busGains[(int)bus];

        internal void OnLoopReleased() => _activeLoops--;

        void Build()
        {
            if (_built)
            {
                return;
            }

            _built = true;
            _oneShotSources = new AudioSource[_oneShotVoices];
            _oneShotFilters = new AudioLowPassFilter[_oneShotVoices];
            _oneShotCues = new AudioCue[_oneShotVoices];
            for (int i = 0; i < _oneShotVoices; i++)
            {
                _oneShotSources[i] = CreateSource("OneShot " + i, out _oneShotFilters[i]);
            }

            _loops = new LoopVoice[_loopVoices];
            for (int i = 0; i < _loopVoices; i++)
            {
                AudioSource source = CreateSource("Loop " + i, out AudioLowPassFilter filter);
                _loops[i] = new LoopVoice(source, filter, this);
            }
        }

        AudioSource CreateSource(string objectName, out AudioLowPassFilter filter)
        {
            var child = new GameObject(objectName);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            filter = child.AddComponent<AudioLowPassFilter>();
            filter.enabled = false;
            return source;
        }
    }
}

using UnityEngine;

namespace Spatium.Services.Audio
{
    /// <summary>
    /// One pooled looping voice: a 2D <see cref="AudioSource"/> with a low-pass filter. Owned by <see cref="UnityAudioService"/>,
    /// which creates it once; acquiring and releasing only flips <see cref="InUse"/>. A silent loop is paused, not stopped,
    /// so it costs no mixing and resumes in phase.
    /// </summary>
    sealed class LoopVoice : ILoopVoice
    {
        const float AudibleGain = 0.0001f;
        const float OpenCutoffHz = 21900f;

        readonly AudioSource _source;
        readonly AudioLowPassFilter _filter;
        readonly UnityAudioService _owner;
        bool _paused;

        public LoopVoice(AudioSource source, AudioLowPassFilter filter, UnityAudioService owner)
        {
            _source = source;
            _filter = filter;
            _owner = owner;
        }

        public bool InUse { get; private set; }

        public AudioCue Cue { get; private set; }

        /// <summary>The gain the caller asked for, before the cue's base gain and the bus.</summary>
        public float RequestedGain { get; private set; }

        /// <summary>Requested gain × cue base gain × the cue's bus gain.</summary>
        public float EffectiveGain => RequestedGain * Cue.BaseGain * _owner.BusGain(Cue.Bus);

        public void Begin(AudioCue cue)
        {
            Cue = cue;
            InUse = true;
            RequestedGain = 0f;
            _source.clip = cue.Clip;
            _source.loop = true;
            _source.volume = 0f;
            _source.pitch = 1f;
            _filter.enabled = false;
            _source.Play();
            _source.Pause();
            _paused = true;
        }

        public void Set(float gain, float pitch, float lowPassHz)
        {
            if (!InUse)
            {
                return;
            }

            RequestedGain = Mathf.Max(0f, gain);
            _source.pitch = Mathf.Clamp(pitch, 0.1f, 3f);
            bool open = lowPassHz >= OpenCutoffHz;
            if (_filter.enabled == open)
            {
                _filter.enabled = !open;
            }

            if (!open)
            {
                _filter.cutoffFrequency = Mathf.Clamp(lowPassHz, 10f, 22000f);
            }

            Apply();
        }

        /// <summary>Re-applies the volume (a bus gain changed).</summary>
        public void Apply()
        {
            float volume = Mathf.Clamp01(EffectiveGain);
            _source.volume = volume;
            bool audible = volume > AudibleGain;
            if (audible && _paused)
            {
                _source.UnPause();
                _paused = false;
            }
            else if (!audible && !_paused)
            {
                _source.Pause();
                _paused = true;
            }
        }

        public void Release()
        {
            if (!InUse)
            {
                return;
            }

            InUse = false;
            _source.Stop();
            _source.clip = null;
            _paused = true;
            Cue = null;
            _owner.OnLoopReleased();
        }
    }
}

namespace Spatium.Services.Audio
{
    /// <summary>
    /// The only way gameplay makes sound (rules §10). Everything spatial is decided by the caller — the scene is a floating-origin
    /// window, so the service plays plain 2D voices at the level, pitch and filter it is told.
    /// </summary>
    public interface IAudioService
    {
        /// <summary>Plays <paramref name="cue"/> once. Dropped silently when the cue's voice limit is reached.</summary>
        /// <param name="cue">What to play.</param>
        /// <param name="gain">Level on top of the cue's base gain (linear).</param>
        /// <param name="pitch">Pitch multiplier on top of the cue's random pitch (1 = none).</param>
        /// <param name="lowPassHz">Low-pass cut-off in Hz; 22000 is open.</param>
        void PlayOneShot(AudioCue cue, float gain = 1f, float pitch = 1f, float lowPassHz = 22000f);

        /// <summary>Takes a looping voice for <paramref name="cue"/>. It starts silent.</summary>
        ILoopVoice AcquireLoop(AudioCue cue);

        /// <summary>Sets one bus's gain (linear, 0..1). Applies to voices already playing and to later ones.</summary>
        void SetBusGain(AudioBus bus, float gain);

        /// <summary>Silences everything that comes out of the speakers; voices keep running so diagnostics still see the mix.</summary>
        void SetMasterMuted(bool muted);
    }
}

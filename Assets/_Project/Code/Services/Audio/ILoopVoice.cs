namespace Spatium.Services.Audio
{
    /// <summary>A persistent looping voice owned by one caller until it is released. Its three controls are set every frame.</summary>
    public interface ILoopVoice
    {
        /// <summary>Sets the voice's level (linear, 0 = silent), pitch (1 = as recorded) and low-pass cut-off (Hz; <see cref="AudioCue.OpenLowPassHz"/> or more = open).</summary>
        void Set(float gain, float pitch, float lowPassHz);

        /// <summary>Hands the voice back to the pool. The reference must not be used afterwards.</summary>
        void Release();
    }
}

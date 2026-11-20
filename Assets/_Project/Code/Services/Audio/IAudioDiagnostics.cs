namespace Spatium.Services.Audio
{
    /// <summary>Read-only view of the audio mix, so a silent run can still see what a listener would hear.</summary>
    public interface IAudioDiagnostics
    {
        /// <summary>True when the master is muted (headless runs start muted).</summary>
        bool Muted { get; }

        /// <summary>Loop voices currently held by a caller.</summary>
        int ActiveLoopCount { get; }

        /// <summary>The held loop at <paramref name="index"/> (0..<see cref="ActiveLoopCount"/>-1).</summary>
        AudioLoopInfo GetActiveLoop(int index);

        /// <summary>The bus's current gain.</summary>
        float GetBusGain(AudioBus bus);
    }
}

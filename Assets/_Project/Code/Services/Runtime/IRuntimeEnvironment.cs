namespace Spatium.Services.Runtime
{
    /// <summary>
    /// Facts about the process, read once into an injected service (global rule: DIP — environment
    /// state is read once, never sampled ad hoc).
    /// </summary>
    public interface IRuntimeEnvironment
    {
        /// <summary>True when the test runner owns the player; the game must not boot over it.</summary>
        bool IsAutomatedTestSession { get; }

        /// <summary>True when the game must make no sound: batch mode, <c>-spatium-mute</c>, or <c>SPATIUM_MUTE=1</c> (see <see cref="AudioMutePolicy"/>).</summary>
        bool AudioMuted { get; }
    }
}

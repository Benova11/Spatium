namespace Spatium.Services.Audio
{
    /// <summary>
    /// The player's volumes (living-vehicle UX §12; S6 T6b), on top of the game's own mix: master on everything that reaches the speakers,
    /// effects on the world and interface buses, ambience on the cabin bus. Linear 0 … 1. A mute the runtime environment demands still wins.
    /// </summary>
    public interface IAudioVolumes
    {
        void SetVolumes(float master, float effects, float ambience);
    }

    /// <summary>No audio in this scene (the entry screen): the volumes apply where the sound plays.</summary>
    public sealed class NullAudioVolumes : IAudioVolumes
    {
        public void SetVolumes(float master, float effects, float ambience)
        {
        }
    }
}

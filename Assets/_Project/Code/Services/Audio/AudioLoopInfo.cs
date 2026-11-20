namespace Spatium.Services.Audio
{
    /// <summary>One active loop's state for diagnostics: its cue's name and the level it is asked to play at (before the master mute).</summary>
    public readonly struct AudioLoopInfo
    {
        public AudioLoopInfo(string cueName, float gain)
        {
            CueName = cueName;
            Gain = gain;
        }

        public string CueName { get; }

        /// <summary>Requested gain × the cue's base gain × its bus gain.</summary>
        public float Gain { get; }
    }
}

namespace Spatium.Services.Audio
{
    /// <summary>The voice handed out when the pool is exhausted or a cue has no clip: accepts every call and makes no sound (Null Object).</summary>
    sealed class NullLoopVoice : ILoopVoice
    {
        public static readonly NullLoopVoice Instance = new NullLoopVoice();

        public void Set(float gain, float pitch, float lowPassHz)
        {
        }

        public void Release()
        {
        }
    }
}

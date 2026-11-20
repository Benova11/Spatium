namespace Spatium.Services.Time
{
    /// <inheritdoc cref="ITimeProvider"/>
    public sealed class UnityTimeProvider : ITimeProvider
    {
        public float DeltaTime => UnityEngine.Time.deltaTime;

        public float UnscaledDeltaTime => UnityEngine.Time.unscaledDeltaTime;

        public double RealtimeSinceStartup => UnityEngine.Time.realtimeSinceStartupAsDouble;

        public int FrameCount => UnityEngine.Time.frameCount;
    }
}

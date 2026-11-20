using Spatium.Gameplay.Session;
using Spatium.Services.Time;

namespace Spatium.Tests.EditMode.Gameplay.Support
{
    /// <summary>Test double: a 60 fps frame clock and an open session gate.</summary>
    public sealed class FixedFrameTime : ITimeProvider, ISessionGate
    {
        public float DeltaTime => 1f / 60f;
        public float UnscaledDeltaTime => 1f / 60f;
        public double RealtimeSinceStartup => 0;
        public int FrameCount => 0;
        public bool IsOpen => true;
    }
}

using Spatium.Services.Input;

namespace Spatium.Tests.EditMode.Gameplay.Support
{
    /// <summary>Test double: session keys set by the test, one frame at a time.</summary>
    public sealed class KeyedSessionInput : ISessionInput
    {
        public SessionInputFrame Frame { get; set; }

        public SessionInputFrame Read() => Frame;

        public static SessionInputFrame Keys(bool warpUp = false, bool warpDown = false, bool pause = false) =>
            new SessionInputFrame(warpUp, warpDown, false, false, pause, false, false, false, false, false, false, false);
    }
}

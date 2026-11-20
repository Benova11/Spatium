namespace Spatium.Gameplay.Session
{
    /// <inheritdoc cref="ISessionGate" />
    public sealed class SessionGate : ISessionGate, ISessionGateControl
    {
        public bool IsOpen { get; private set; }

        public void Open() => IsOpen = true;
    }
}

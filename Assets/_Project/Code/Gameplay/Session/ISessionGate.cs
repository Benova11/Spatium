namespace Spatium.Gameplay.Session
{
    /// <summary>Whether the session has finished starting and the loop may run.</summary>
    public interface ISessionGate
    {
        bool IsOpen { get; }
    }
}

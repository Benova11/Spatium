namespace Spatium.Gameplay.Session
{
    /// <summary>Opens the gate once the startup list has run. Held by the session controller only.</summary>
    public interface ISessionGateControl
    {
        void Open();
    }
}

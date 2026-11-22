namespace Spatium.Gameplay.Cameras
{
    /// <summary>The cockpit head as a command (scripted runs and look captures): a head pose and field of view, within the limits.</summary>
    public interface ICockpitLookCommands
    {
        /// <summary>Yaw (right +) and pitch (up +) from the seat's forward, and the vertical field of view, degrees.</summary>
        void SetHead(float yawDegrees, float pitchDegrees, float fieldOfView);
    }
}

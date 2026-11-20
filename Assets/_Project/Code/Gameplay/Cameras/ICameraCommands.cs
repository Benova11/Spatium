namespace Spatium.Gameplay.Cameras
{
    /// <summary>Camera commands from scripted runs and, later, saved views.</summary>
    public interface ICameraCommands
    {
        /// <summary>Places the camera at a compass bearing from the focus (0 = north of it, 90 = east), an elevation and a distance in metres.</summary>
        void SetOrbit(float azimuthDegrees, float elevationDegrees, float distance);
    }
}

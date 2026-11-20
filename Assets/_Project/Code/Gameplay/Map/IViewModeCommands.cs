namespace Spatium.Gameplay.Map
{
    /// <summary>View commands from the HUD and scripted runs.</summary>
    public interface IViewModeCommands
    {
        void SetMapOpen(bool open);

        /// <summary>Sets the map's viewing distance in metres (the distance from the camera to the focus).</summary>
        void SetMapViewDistance(double metres);

        void FocusNext();
    }
}

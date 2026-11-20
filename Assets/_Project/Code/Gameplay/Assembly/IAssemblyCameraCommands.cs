namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The hall camera's commands, for the UI's buttons and scripted runs. Each takes effect at once (no easing); the
    /// keys and mouse ease through the same state.
    /// </summary>
    public interface IAssemblyCameraCommands
    {
        /// <summary>Orbits the focus at a bearing (0 = from +Z, 90 = from +X), an elevation and a distance in metres.</summary>
        void SetOrbit(float azimuthDegrees, float elevationDegrees, float distance);

        /// <summary>Moves the focus up or down the vehicle axis, metres above the hall floor.</summary>
        void SetFocusHeight(float height);

        /// <summary>Frames the whole vehicle (the stand when the hall is empty), keeping the bearing and elevation.</summary>
        void FrameAll();

        /// <summary>Frames the selected part and its sub-assembly; frames all when nothing is selected.</summary>
        void FrameSelection();

        /// <summary>The default bearing and elevation, framing the whole vehicle.</summary>
        void ResetView();
    }
}

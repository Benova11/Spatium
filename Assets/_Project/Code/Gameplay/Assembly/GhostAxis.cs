namespace Spatium.Gameplay.Assembly
{
    /// <summary>An axis the ghost turns about (UX §5: <c>W</c>/<c>S</c> pitch, <c>A</c>/<c>D</c> yaw, <c>Q</c>/<c>E</c> roll).</summary>
    public enum GhostAxis
    {
        Pitch = 0,
        Yaw = 1,

        /// <summary>About the attachment axis: snapped, in Core's roll steps; also rolls a selected placed part.</summary>
        Roll = 2,
    }
}

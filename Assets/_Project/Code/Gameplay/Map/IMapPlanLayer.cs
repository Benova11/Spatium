namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// What the map's camera needs from the plan layer, read at the start of the next frame (the plan layer draws after the
    /// camera has moved): the extent of the drawn plan (for <c>Home</c>) and whether the wheel belongs to a gizmo handle or
    /// the UI under the pointer.
    /// </summary>
    public interface IMapPlanLayer
    {
        /// <summary>The farthest drawn point from the draw frame's body centre, m; 0 when nothing is drawn.</summary>
        double DrawnExtent { get; }

        /// <summary>The wheel steps a gizmo handle (or the pointer is over the UI): the camera must not zoom.</summary>
        bool ConsumesWheel { get; }
    }
}

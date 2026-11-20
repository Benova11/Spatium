namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// The plan layer's frame-to-frame state shared with the map camera (<see cref="IMapPlanLayer"/> / <see cref="IMapPlanLayerState"/>):
    /// plain values, so the camera does not depend on the presenters that depend on its projection.
    /// </summary>
    public sealed class MapPlanLayerState : IMapPlanLayer, IMapPlanLayerState
    {
        public double DrawnExtent { get; private set; }

        public bool ConsumesWheel { get; private set; }

        public void SetDrawnExtent(double metres) => DrawnExtent = metres;

        public void SetConsumesWheel(bool consumes) => ConsumesWheel = consumes;
    }
}

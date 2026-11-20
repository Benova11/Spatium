namespace Spatium.Gameplay.Map
{
    /// <summary>The plan layer's side of <see cref="IMapPlanLayer"/>: the drawing and interaction presenters write it each frame.</summary>
    public interface IMapPlanLayerState
    {
        void SetDrawnExtent(double metres);

        void SetConsumesWheel(bool consumes);
    }
}

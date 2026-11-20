namespace Spatium.Gameplay.Assembly
{
    /// <summary>The writer of <see cref="IAssemblySelection"/>: held by the hall's interaction only.</summary>
    public interface IAssemblySelectionControl : IAssemblySelection
    {
        void SetHovered(int instanceId);

        void SetSelected(int instanceId);

        void SetLifted(int instanceId);
    }
}

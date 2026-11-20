namespace Spatium.Gameplay.Assembly
{
    /// <summary>The catalogue's filters (vehicle-assembly UX §3), for the UI and scripted runs.</summary>
    public interface ICatalogueCommands
    {
        void SetSearch(string text);

        /// <summary>Toggles the chip of <see cref="ICatalogueModel.StandardDiameters"/>[<paramref name="index"/>] (multi-select).</summary>
        void ToggleDiameter(int index);

        void ToggleFitsSelection();

        void ToggleGroup(CatalogueGroup group);

        void SetSort(CatalogueSort sort);
    }
}

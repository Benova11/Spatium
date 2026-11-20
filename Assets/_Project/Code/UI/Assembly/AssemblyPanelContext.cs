using Spatium.UI.Formatting;

namespace Spatium.UI.Assembly
{
    /// <summary>The screen's presentation state, formatter and part-panel writer, as one dependency of its panel presenters (rules §1 facade).</summary>
    public sealed class AssemblyPanelContext
    {
        public AssemblyPanelContext(IAssemblyUiState ui, IAssemblyUiCommands uiCommands, IUnitFormatter format, PartPanelFiller filler)
        {
            Ui = ui;
            UiCommands = uiCommands;
            Format = format;
            Filler = filler;
        }

        /// <summary>Overlays, hover card, browser, hidden UI.</summary>
        public IAssemblyUiState Ui { get; }

        public IAssemblyUiCommands UiCommands { get; }

        /// <summary>The one formatter.</summary>
        public IUnitFormatter Format { get; }

        /// <summary>Writes part details into a part panel.</summary>
        public PartPanelFiller Filler { get; }
    }
}

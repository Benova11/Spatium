using Spatium.UI.Formatting;

namespace Spatium.UI.Assembly
{
    /// <summary>The screen's presentation state, formatter, words and part-panel writer, as one dependency of its panel presenters (rules §1 facade).</summary>
    public sealed class AssemblyPanelContext
    {
        public AssemblyPanelContext(IAssemblyUiState ui, IAssemblyUiCommands uiCommands, IUnitFormatter format, IAssemblyText text, IPartPanelFiller filler)
        {
            Ui = ui;
            UiCommands = uiCommands;
            Format = format;
            Text = text;
            Filler = filler;
        }

        /// <summary>Overlays, hover card, browser, hidden UI.</summary>
        public IAssemblyUiState Ui { get; }

        public IAssemblyUiCommands UiCommands { get; }

        /// <summary>The one formatter.</summary>
        public IUnitFormatter Format { get; }

        /// <summary>The screen's words.</summary>
        public IAssemblyText Text { get; }

        /// <summary>Writes part details into a part panel.</summary>
        public IPartPanelFiller Filler { get; }
    }
}

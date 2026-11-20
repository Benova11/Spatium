namespace Spatium.UI.Assembly
{
    /// <summary>The screen's presentation toggles (<see cref="IAssemblyUiState"/>), for its controls, keys and scripted runs.</summary>
    public interface IAssemblyUiCommands
    {
        void ToggleCentresOverlay();

        void ToggleRuler();

        /// <summary>Shows the catalogue card's hover card (null hides it).</summary>
        void HoverCard(string partId);

        /// <summary>Opens the craft browser to open a craft.</summary>
        void OpenBrowser();

        /// <summary>Opens the craft browser to save under a new name.</summary>
        void OpenBrowserToSave();

        void CloseBrowser();

        void ToggleUiHidden();
    }
}

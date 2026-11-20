namespace Spatium.UI.Assembly
{
    /// <inheritdoc cref="IAssemblyUiState"/>
    public sealed class AssemblyUiState : IAssemblyUiState, IAssemblyUiCommands
    {
        public int Revision { get; private set; }

        public bool CentresOverlay { get; private set; }

        public bool Ruler { get; private set; } = true;

        public string HoveredCard { get; private set; }

        public bool BrowserOpen { get; private set; }

        public bool BrowserSaving { get; private set; }

        public bool UiHidden { get; private set; }

        public void ToggleCentresOverlay()
        {
            CentresOverlay = !CentresOverlay;
            Revision++;
        }

        public void ToggleRuler()
        {
            Ruler = !Ruler;
            Revision++;
        }

        public void HoverCard(string partId)
        {
            if (partId != HoveredCard)
            {
                HoveredCard = partId;
                Revision++;
            }
        }

        public void OpenBrowser() => SetBrowser(true, false);

        public void OpenBrowserToSave() => SetBrowser(true, true);

        public void CloseBrowser() => SetBrowser(false, false);

        public void ToggleUiHidden()
        {
            UiHidden = !UiHidden;
            Revision++;
        }

        void SetBrowser(bool open, bool saving)
        {
            BrowserOpen = open;
            BrowserSaving = saving;
            Revision++;
        }
    }
}

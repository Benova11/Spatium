namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The assembly screen's own presentation state, read-only: which overlays are on, which catalogue card is hovered, whether
    /// the craft browser is open and in which mode, whether the UI is hidden (<c>F2</c>). Poll <see cref="Revision"/>.
    /// </summary>
    public interface IAssemblyUiState
    {
        int Revision { get; }

        /// <summary>The centres overlay (CoM wet/dry and track, CoT, CoP; <c>F3</c>).</summary>
        bool CentresOverlay { get; }

        /// <summary>The height ruler along the stack.</summary>
        bool Ruler { get; }

        /// <summary>The catalogue card under the pointer (its part id); null when none.</summary>
        string HoveredCard { get; }

        /// <summary>The craft browser is open.</summary>
        bool BrowserOpen { get; }

        /// <summary>The browser was opened to save (a name field and Save as), not to open.</summary>
        bool BrowserSaving { get; }

        /// <summary>Every panel hidden (<c>F2</c>).</summary>
        bool UiHidden { get; }
    }
}

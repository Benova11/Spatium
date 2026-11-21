namespace Spatium.UI.Hud
{
    /// <summary>The PROG chip's list (planning UX §6.1 "click opens a list upward"), for the chip and for scripted captures.</summary>
    public interface IProgramList
    {
        /// <summary>The list is open.</summary>
        bool ListOpen { get; }

        /// <summary>Opens or closes the list.</summary>
        void ToggleList();
    }
}

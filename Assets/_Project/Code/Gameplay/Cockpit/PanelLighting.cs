namespace Spatium.Gameplay.Cockpit
{
    /// <summary>The panel lighting mode (return UX §11.4), read-only.</summary>
    public interface IPanelLighting
    {
        PanelLightMode Mode { get; }
    }

    /// <summary>The panel lighting as commands: <c>F4</c> cycles; scripted runs set a mode.</summary>
    public interface IPanelLightingCommands
    {
        /// <summary>DAY → DIM → NIGHT → DAY.</summary>
        void Cycle();

        void Set(PanelLightMode mode);
    }

    /// <inheritdoc cref="IPanelLighting"/>
    public sealed class PanelLighting : IPanelLighting, IPanelLightingCommands
    {
        public PanelLightMode Mode { get; private set; } = PanelLightMode.Day;

        public void Cycle()
        {
            Mode = Mode == PanelLightMode.Day ? PanelLightMode.Dim : Mode == PanelLightMode.Dim ? PanelLightMode.Night : PanelLightMode.Day;
        }

        public void Set(PanelLightMode mode)
        {
            Mode = mode;
        }
    }
}

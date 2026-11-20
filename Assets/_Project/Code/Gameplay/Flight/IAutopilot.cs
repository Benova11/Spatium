namespace Spatium.Gameplay.Flight
{
    /// <summary>The flight computer's programs. The pilot's controls always override (design §5).</summary>
    public interface IAutopilot
    {
        bool AscentEngaged { get; }

        /// <summary>Flies the launch-to-orbit program from the pad.</summary>
        void EngageAscent();

        void Disengage();
    }
}

namespace Spatium.Gameplay.Sky
{
    /// <summary>
    /// A viewpoint that needs the Sun's nearest shadows on something small (read-only): while active, the first two shadow cascades end
    /// at its distances, m. The cockpit's cabin is two metres across: in a vehicle-sized cascade its soft goods self-shadow in
    /// ten-centimetre blocks.
    /// </summary>
    public interface IShadowFocus
    {
        bool Active { get; }
        double FirstCascade { get; }
        double SecondCascade { get; }
    }
}

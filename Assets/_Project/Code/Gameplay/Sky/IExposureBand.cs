namespace Spatium.Gameplay.Sky
{
    /// <summary>
    /// A viewpoint's band for the scene exposure (EV100), read-only: while active the camera operator (<see cref="SkyPresenter"/>) holds
    /// its metered exposure inside it — the cockpit meters on the cabin, not on the sunlit world outside.
    /// </summary>
    public interface IExposureBand
    {
        bool Active { get; }
        double Min { get; }
        double Max { get; }
    }
}

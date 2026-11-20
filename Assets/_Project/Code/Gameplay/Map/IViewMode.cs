namespace Spatium.Gameplay.Map
{
    /// <summary>Which view the player is in. Read by presenters that only run in one of them.</summary>
    public interface IViewMode
    {
        bool MapOpen { get; }
    }
}

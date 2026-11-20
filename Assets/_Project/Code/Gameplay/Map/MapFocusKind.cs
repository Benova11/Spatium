namespace Spatium.Gameplay.Map
{
    /// <summary>What the map is focused on (planning UX §8 focus cycle: Vehicle → Target → nodes → bodies).</summary>
    public enum MapFocusKind
    {
        Vehicle,
        Target,
        Node,
        Body,
    }
}

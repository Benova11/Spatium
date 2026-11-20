namespace Spatium.Core.Vehicles
{
    /// <summary>Which neighbour a decoupler stays attached to when it fires.</summary>
    public enum DecouplerSide
    {
        /// <summary>It stays with its parent part; its children separate.</summary>
        Parent,

        /// <summary>It stays with its children; it separates from its parent.</summary>
        Child,
    }
}

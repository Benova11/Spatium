namespace Spatium.Gameplay.Assembly
{
    /// <summary>The order of the cards inside each catalogue group.</summary>
    public enum CatalogueSort
    {
        /// <summary>By name, A–Z.</summary>
        Name = 0,
        /// <summary>By wet mass, lightest first.</summary>
        Mass = 1,
        /// <summary>By largest stack diameter, smallest first.</summary>
        Diameter = 2,
    }
}

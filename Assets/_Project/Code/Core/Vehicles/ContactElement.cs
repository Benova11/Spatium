namespace Spatium.Core.Vehicles
{
    /// <summary>What touches the ground at a contact point.</summary>
    public enum ContactElement
    {
        /// <summary>A deployed landing leg's footpad (spring-damper strut).</summary>
        Leg,

        /// <summary>A point on a part's hull rim (stiff penalty contact).</summary>
        Hull,
    }
}

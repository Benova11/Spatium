namespace Spatium.Core.Orbits
{
    /// <summary>Which crossing of a radius is wanted: moving away from the body or towards it.</summary>
    public enum RadialDirection
    {
        /// <summary>Crossing the radius while the distance grows (e.g. leaving a sphere of influence).</summary>
        Outward = 0,

        /// <summary>Crossing the radius while the distance shrinks (e.g. reaching a body's surface).</summary>
        Inward = 1,
    }
}

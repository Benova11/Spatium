namespace Spatium.Gameplay.Vehicles
{
    /// <summary>The loaded shared vehicle effect prefabs. Filled by the session's preload step.</summary>
    public interface IEffectVisualLibrary
    {
        /// <summary>The exhaust smoke prefab every vehicle view is given one instance of.</summary>
        ExhaustTrailView ExhaustTrail { get; }

        /// <summary>The surface dust prefab every vehicle view is given one instance of.</summary>
        SurfaceDustView SurfaceDust { get; }
    }
}

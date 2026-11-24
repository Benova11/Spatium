namespace Spatium.Gameplay.Vehicles
{
    /// <summary>The loaded shared vehicle effect prefabs. Filled by the session's preload step.</summary>
    public interface IEffectVisualLibrary
    {
        /// <summary>The exhaust smoke prefab every vehicle view is given one instance of.</summary>
        ExhaustTrailView ExhaustTrail { get; }

        /// <summary>The surface dust prefab every vehicle view is given one instance of.</summary>
        SurfaceDustView SurfaceDust { get; }

        /// <summary>The entry plasma prefab every vehicle view is given one instance of.</summary>
        Spatium.Gameplay.Entry.EntryEffectsView EntryEffects { get; }

        /// <summary>The splash prefab every vehicle view is given one instance of.</summary>
        Spatium.Gameplay.Sea.SplashView Splash { get; }

        /// <summary>The ocean surface prefab (one instance per session, under the scene's vehicle root).</summary>
        Spatium.Gameplay.Sea.OceanSurfaceView Ocean { get; }

        /// <summary>The exhaust column prefab (one instance per session, under the scene's vehicle root).</summary>
        ExhaustColumnView ExhaustColumn { get; }

        /// <summary>The parachute set prefab (one instance per deployed set, pooled): the canopy look's set view.</summary>
        ParachuteCanopyView Parachute { get; }

        /// <summary>The material a part with no art is drawn with (a plain HDRP/Lit white).</summary>
        UnityEngine.Material PartPlaceholder { get; }
    }
}

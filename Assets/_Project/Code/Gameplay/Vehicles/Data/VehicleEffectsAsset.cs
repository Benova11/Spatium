using UnityEngine;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// The shared effects every vehicle is given, by address (rules §8: no hard scene references). Written by the content builders,
    /// which make the prefabs addressable; loaded at session start by <see cref="EffectVisualLibrary"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Vehicles/Vehicle Effects", fileName = "VehicleEffects")]
    public sealed class VehicleEffectsAsset : ScriptableObject
    {
        [Tooltip("Addressable address of the exhaust smoke prefab (an ExhaustTrailView at its root).")]
        [SerializeField] string _exhaustTrailAddress;
        [Tooltip("Addressable address of the surface dust prefab (a SurfaceDustView at its root).")]
        [SerializeField] string _surfaceDustAddress;
        [Tooltip("Addressable address of the entry plasma prefab (an EntryEffectsView at its root).")]
        [SerializeField] string _entryEffectsAddress;
        [Tooltip("Addressable address of the splash prefab (a SplashView at its root).")]
        [SerializeField] string _splashAddress;
        [Tooltip("Addressable address of the ocean surface prefab (an OceanSurfaceView at its root).")]
        [SerializeField] string _oceanAddress;
        [Tooltip("Addressable address of the parachute set prefab (a ParachuteCanopyView at its root: the canopy look per canopy).")]
        [SerializeField] string _parachuteAddress;
        [Tooltip("A canopy's distance from its attach point over its nominal diameter (suspension lines and riser; Knacke ≈ 1–1.5).")]
        [SerializeField] float _riserLengthPerDiameter = 1.4f;

#if UNITY_EDITOR
        /// <summary>Editor authoring entry point for the art import; not available in a player.</summary>
        public void EditorAuthor(string exhaustTrailAddress)
        {
            _exhaustTrailAddress = exhaustTrailAddress;
        }

        /// <summary>Editor authoring entry point for the art import: the surface dust prefab's address.</summary>
        public void EditorAuthorDust(string surfaceDustAddress)
        {
            _surfaceDustAddress = surfaceDustAddress;
        }

        /// <summary>Editor authoring entry point for the entry-look builder: the plasma, splash, ocean and parachute prefabs' addresses.</summary>
        public void EditorAuthorReturn(string entryEffectsAddress, string splashAddress, string oceanAddress, string parachuteAddress)
        {
            _entryEffectsAddress = entryEffectsAddress;
            _splashAddress = splashAddress;
            _oceanAddress = oceanAddress;
            _parachuteAddress = parachuteAddress;
        }
#endif

        public string ParachuteAddress => _parachuteAddress;
        public float RiserLengthPerDiameter => _riserLengthPerDiameter;

        public string ExhaustTrailAddress => _exhaustTrailAddress;

        public string SurfaceDustAddress => _surfaceDustAddress;

        public string EntryEffectsAddress => _entryEffectsAddress;

        public string SplashAddress => _splashAddress;

        public string OceanAddress => _oceanAddress;
    }
}

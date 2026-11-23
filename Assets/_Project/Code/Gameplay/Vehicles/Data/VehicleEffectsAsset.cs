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
        [Tooltip("Addressable address of the exhaust column prefab (an ExhaustColumnView at its root).")]
        [SerializeField] string _exhaustColumnAddress;
        [Tooltip("Addressable address of the material a part without art is drawn with (an HDRP/Lit material: no shader is looked up by name at run time).")]
        [SerializeField] string _partPlaceholderAddress;
        [Tooltip("A disreefed set still drawn as filling while this much fill time is left, s, and it is under this share of its full drag area.")]
        [SerializeField] float _fillingTime = 0.05f;
        [SerializeField] float _fillingInflation = 0.6f;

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

        /// <summary>Editor authoring entry point for the exhaust column's builder: its prefab's address.</summary>
        public void EditorAuthorColumn(string exhaustColumnAddress)
        {
            _exhaustColumnAddress = exhaustColumnAddress;
        }
        /// <summary>Editor authoring entry point for the placeholder's builder: the part placeholder material's address.</summary>
        public void EditorAuthorPartPlaceholder(string partPlaceholderAddress)
        {
            _partPlaceholderAddress = partPlaceholderAddress;
        }
#endif

        public string PartPlaceholderAddress => _partPlaceholderAddress;

        public string ExhaustColumnAddress => _exhaustColumnAddress;

        public string ParachuteAddress => _parachuteAddress;
        public float FillingTime => _fillingTime;
        public float FillingInflation => _fillingInflation;

        public string ExhaustTrailAddress => _exhaustTrailAddress;

        public string SurfaceDustAddress => _surfaceDustAddress;

        public string EntryEffectsAddress => _entryEffectsAddress;

        public string SplashAddress => _splashAddress;

        public string OceanAddress => _oceanAddress;
    }
}

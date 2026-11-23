using UnityEngine;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// The shared effects every vehicle is given, by address (rules §8: no hard scene references). Written by the art import,
    /// which makes the prefabs addressable; loaded at session start by <see cref="EffectVisualLibrary"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Vehicles/Vehicle Effects", fileName = "VehicleEffects")]
    public sealed class VehicleEffectsAsset : ScriptableObject
    {
        [Tooltip("Addressable address of the exhaust smoke prefab (an ExhaustTrailView at its root).")]
        [SerializeField] string _exhaustTrailAddress;
        [Tooltip("Addressable address of the surface dust prefab (a SurfaceDustView at its root).")]
        [SerializeField] string _surfaceDustAddress;
        [Tooltip("Addressable address of the parachute set prefab (a ParachuteCanopyView at its root).")]
        [SerializeField] string _parachuteAddress;
        [Tooltip("Addressable address of the sea patch laid under a vehicle on the water (a SeaPatchView at its root).")]
        [SerializeField] string _seaPatchAddress;
        [Tooltip("A canopy's distance from its attach point over its nominal diameter (suspension lines and riser; Knacke ≈ 1–1.5).")]
        [SerializeField] float _riserLengthPerDiameter = 1.4f;
        [Tooltip("The sea patch's radius, m, and how far below a vehicle it is shown, m above the sea.")]
        [SerializeField] float _seaPatchRadius = 40000f;
        [SerializeField] float _seaPatchBelow = 30000f;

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

        /// <summary>Editor authoring entry point for the art import: the recovery effects' addresses.</summary>
        public void EditorAuthorRecovery(string parachuteAddress, string seaPatchAddress)
        {
            _parachuteAddress = parachuteAddress;
            _seaPatchAddress = seaPatchAddress;
        }
#endif

        public string ParachuteAddress => _parachuteAddress;
        public string SeaPatchAddress => _seaPatchAddress;
        public float RiserLengthPerDiameter => _riserLengthPerDiameter;
        public float SeaPatchRadius => _seaPatchRadius;
        public float SeaPatchBelow => _seaPatchBelow;

        public string ExhaustTrailAddress => _exhaustTrailAddress;

        public string SurfaceDustAddress => _surfaceDustAddress;
    }
}

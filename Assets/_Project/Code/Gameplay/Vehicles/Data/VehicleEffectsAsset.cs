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
#endif

        public string ExhaustTrailAddress => _exhaustTrailAddress;

        public string SurfaceDustAddress => _surfaceDustAddress;
    }
}

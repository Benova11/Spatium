using System.Collections.Generic;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>Every part the session knows — the catalogue.</summary>
    [CreateAssetMenu(menuName = "Spatium/Vehicles/Part Library", fileName = "PartLibrary")]
    public sealed class PartLibraryAsset : ScriptableObject
    {
        [SerializeField] List<PartAsset> _parts = new List<PartAsset>();

#if UNITY_EDITOR
        /// <summary>Editor authoring entry point for the content builders; not available in a player.</summary>
        public void EditorAuthor(List<PartAsset> parts)
        {
            _parts = parts;
        }
#endif

        public IReadOnlyList<PartAsset> Parts => _parts;
    }
}

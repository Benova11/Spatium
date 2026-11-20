using System.Collections.Generic;
using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>Every pad set the launch site can stand up (a new pad is an entry here, not code). Written by the art import.</summary>
    [CreateAssetMenu(menuName = "Spatium/Sites/Launch Facility Library", fileName = "LaunchFacilities")]
    public sealed class LaunchFacilityLibraryAsset : ScriptableObject
    {
        [SerializeField] List<LaunchFacilityAsset> _facilities = new List<LaunchFacilityAsset>();

#if UNITY_EDITOR
        /// <summary>Editor authoring entry point for the art import; not available in a player.</summary>
        public void EditorAuthor(List<LaunchFacilityAsset> facilities) => _facilities = facilities;
#endif

        public IReadOnlyList<LaunchFacilityAsset> Facilities => _facilities;
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// Every pad set the launch site can stand up (a new pad is an entry here, not code), and the site's own pieces every pad set shares
    /// (Sprint 6 T2: the ground patch, the lightning towers, the water tower, the far assembly building — authored in the site frame,
    /// whose origin is at sea level under the vehicle axis). Written by the art import.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Sites/Launch Facility Library", fileName = "LaunchFacilities")]
    public sealed class LaunchFacilityLibraryAsset : ScriptableObject
    {
        [SerializeField] List<LaunchFacilityAsset> _facilities = new List<LaunchFacilityAsset>();
        [Tooltip("Addressable addresses of the site's shared pieces, all in the site frame (origin at sea level under the vehicle axis).")]
        [SerializeField] List<string> _sitePieceAddresses = new List<string>();

#if UNITY_EDITOR
        /// <summary>Editor authoring entry point for the art import; not available in a player.</summary>
        public void EditorAuthor(List<LaunchFacilityAsset> facilities, List<string> sitePieceAddresses)
        {
            _facilities = facilities;
            _sitePieceAddresses = sitePieceAddresses;
        }
#endif

        public IReadOnlyList<LaunchFacilityAsset> Facilities => _facilities;

        public IReadOnlyList<string> SitePieceAddresses => _sitePieceAddresses;
    }
}

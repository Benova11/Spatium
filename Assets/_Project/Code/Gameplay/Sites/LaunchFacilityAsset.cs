using System.Collections.Generic;
using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// The launch pad's art as data (rules §8–§9): the addresses of its facility pieces, which share one pad frame (origin on
    /// the apron under the vehicle axis), and the height of the mount's vehicle plane in that frame. Written by the art import
    /// from the facilities' sidecars (<c>node_vehicle</c> on the mount); read at session start.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Sites/Launch Facility", fileName = "LaunchFacility")]
    public sealed class LaunchFacilityAsset : ScriptableObject
    {
        [Tooltip("Addressable addresses of the facility pieces, all in the pad frame.")]
        [SerializeField] List<string> _pieceAddresses = new List<string>();
        [Tooltip("Height of the mount's vehicle plane (where the vehicle's stack bottom rests) above the pad frame's origin, metres.")]
        [SerializeField] double _vehiclePlaneHeight;

#if UNITY_EDITOR
        /// <summary>Editor authoring entry point for the art import; not available in a player.</summary>
        public void EditorAuthor(List<string> pieceAddresses, double vehiclePlaneHeight)
        {
            _pieceAddresses = pieceAddresses;
            _vehiclePlaneHeight = vehiclePlaneHeight;
        }
#endif

        public IReadOnlyList<string> PieceAddresses => _pieceAddresses;
        public double VehiclePlaneHeight => _vehiclePlaneHeight;
    }
}

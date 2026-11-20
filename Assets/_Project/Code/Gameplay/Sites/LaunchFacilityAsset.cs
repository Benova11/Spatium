using System.Collections.Generic;
using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// One pad set's art as data (rules §8–§9): the addresses of its facility pieces, which share one pad frame (origin on
    /// the apron under the vehicle axis), and its mount's vehicle plane — the height in that frame and the diameter of the
    /// vehicle base it seats. Written by the art import from the facilities' sidecars (<c>node_vehicle</c> on the mount);
    /// chosen per vehicle by <see cref="ILaunchFacilitySelection"/> at session start.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Sites/Launch Facility", fileName = "LaunchFacility")]
    public sealed class LaunchFacilityAsset : ScriptableObject
    {
        [Tooltip("The pad set's id (its pieces' id prefix: pad, pad9).")]
        [SerializeField] string _id;
        [Tooltip("Addressable addresses of the facility pieces, all in the pad frame.")]
        [SerializeField] List<string> _pieceAddresses = new List<string>();
        [Tooltip("Height of the mount's vehicle plane (where the vehicle's stack bottom rests) above the pad frame's origin, metres.")]
        [SerializeField] double _vehiclePlaneHeight;
        [Tooltip("Diameter of the vehicle base the mount seats (its node_vehicle), metres.")]
        [SerializeField] double _vehicleDiameter;

#if UNITY_EDITOR
        /// <summary>Editor authoring entry point for the art import; not available in a player.</summary>
        public void EditorAuthor(string id, List<string> pieceAddresses, double vehiclePlaneHeight, double vehicleDiameter)
        {
            _id = id;
            _pieceAddresses = pieceAddresses;
            _vehiclePlaneHeight = vehiclePlaneHeight;
            _vehicleDiameter = vehicleDiameter;
        }
#endif

        public string Id => _id;
        public IReadOnlyList<string> PieceAddresses => _pieceAddresses;
        public double VehiclePlaneHeight => _vehiclePlaneHeight;

        /// <summary>Diameter of the vehicle base the mount seats, m.</summary>
        public double VehicleDiameter => _vehicleDiameter;
    }
}

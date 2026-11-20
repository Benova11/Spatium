using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>The scene object vehicle views live under. Handed to the factory by the scope, with the shared effect prefabs vehicles are given.</summary>
    public sealed class VehicleRoot : MonoBehaviour
    {
        [SerializeField] ExhaustTrailView _exhaustTrailPrefab;

        public ExhaustTrailView ExhaustTrailPrefab => _exhaustTrailPrefab;
    }
}

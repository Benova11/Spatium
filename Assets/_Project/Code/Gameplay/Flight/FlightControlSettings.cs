using UnityEngine;

namespace Spatium.Gameplay.Flight
{
    /// <summary>Tunables of manual flight control (UX spec §5).</summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Flight Control", fileName = "FlightControlSettings")]
    public sealed class FlightControlSettings : ScriptableObject
    {
        [SerializeField] float _throttleRatePerSecond = 0.5f;
        [SerializeField] float _fineControlScale = 0.25f;

        public float ThrottleRatePerSecond => _throttleRatePerSecond;
        public float FineControlScale => _fineControlScale;
    }
}

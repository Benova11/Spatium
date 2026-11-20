using UnityEngine;

namespace Spatium.Gameplay.Flight
{
    /// <summary>Tunables of manual flight control (UX spec §5).</summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Flight Control", fileName = "FlightControlSettings")]
    public sealed class FlightControlSettings : ScriptableObject
    {
        [SerializeField] float _throttleRatePerSecond = 0.5f;
        [SerializeField] float _fineControlScale = 0.25f;

        [Header("Ascent program (vacuum-tuned until the atmosphere lands)")]
        [SerializeField] double _ascentTargetAltitude = 200000;
        [SerializeField] double _ascentPitchOverSpeed = 40;
        [SerializeField] double _ascentTurnEndAltitude = 100000;
        [SerializeField] double _ascentTurnShape = 0.3;
        [SerializeField] double _ascentFinalPitchDegrees = 5;
        [Tooltip("Above this altitude the open-loop turn hands over to closed-loop steering.")]
        [SerializeField] double _ascentHandoverAltitude = 60000;
        [SerializeField] double _ascentAzimuthDegrees = 90;
        [SerializeField] double _ascentMaxAccelerationG = 4;
        [SerializeField] double _ascentJettisonAltitude = 110000;

        public Spatium.Core.Flight.AscentParameters AscentProgram => new Spatium.Core.Flight.AscentParameters(
            _ascentTargetAltitude, _ascentPitchOverSpeed, _ascentTurnEndAltitude, _ascentTurnShape,
            _ascentFinalPitchDegrees * Spatium.Core.Math.MathD.DegreesToRadians,
            _ascentHandoverAltitude,
            _ascentAzimuthDegrees * Spatium.Core.Math.MathD.DegreesToRadians,
            _ascentMaxAccelerationG * Spatium.Core.Math.PhysicalConstants.StandardGravity,
            _ascentJettisonAltitude);

        public float ThrottleRatePerSecond => _throttleRatePerSecond;
        public float FineControlScale => _fineControlScale;
    }
}

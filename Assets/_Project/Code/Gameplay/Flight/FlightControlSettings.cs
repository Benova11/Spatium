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
        [SerializeField] double _ascentApoapsisAltitude = 200000;
        [SerializeField] double _ascentPeriapsisAltitude = 185000;
        [SerializeField] double _ascentPitchOverSpeed = 60;
        [SerializeField] double _ascentTurnEndAltitude = 250000;
        [SerializeField] double _ascentTurnShape = 0.5;
        [SerializeField] double _ascentFinalPitchDegrees = 5;
        [SerializeField] double _ascentAzimuthDegrees = 90;
        [SerializeField] double _ascentMaxAccelerationG = 4;

        public Spatium.Core.Flight.AscentParameters AscentProgram => new Spatium.Core.Flight.AscentParameters(
            _ascentApoapsisAltitude, _ascentPeriapsisAltitude, _ascentPitchOverSpeed, _ascentTurnEndAltitude, _ascentTurnShape,
            _ascentFinalPitchDegrees * Spatium.Core.Math.MathD.DegreesToRadians,
            _ascentAzimuthDegrees * Spatium.Core.Math.MathD.DegreesToRadians,
            _ascentMaxAccelerationG * Spatium.Core.Math.PhysicalConstants.StandardGravity);

        public float ThrottleRatePerSecond => _throttleRatePerSecond;
        public float FineControlScale => _fineControlScale;
    }
}

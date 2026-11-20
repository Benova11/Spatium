using UnityEngine;

namespace Spatium.Gameplay.Flight
{
    /// <summary>
    /// Tunables of manual flight control (UX spec §5) and the ascent program's defaults (Core's <c>AscentParameters</c>):
    /// what a design from the hall flies (its kick derived from its thrust-to-weight), and the mission values every vehicle
    /// shares. A stock vehicle brings its own kick, limits and hand-over (<c>AscentProgramData</c> on its asset); the session's
    /// program is assembled by <see cref="IAscentProgramSource"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Flight Control", fileName = "FlightControlSettings")]
    public sealed class FlightControlSettings : ScriptableObject
    {
        [SerializeField] float _throttleRatePerSecond = 0.5f;
        [SerializeField] float _fineControlScale = 0.25f;

        [Header("Ascent program (tuned for LV-1 through the 1976 atmosphere; Tests/EditMode/Sim/AscentMission.Lv1Parameters)")]
        [SerializeField] double _ascentTargetAltitude = 200000;
        [Tooltip("Air-relative speed at which the pitch kick starts, m/s.")]
        [SerializeField] double _ascentPitchOverSpeed = 35;
        [Tooltip("The kick's tilt from the vertical, held until the air-relative velocity has tilted as far.")]
        [SerializeField] double _ascentPitchKickDegrees = 7;
        [Tooltip("Past max-Q, the zero-angle-of-attack gravity turn hands over to closed-loop steering below this dynamic pressure, Pa.")]
        [SerializeField] double _ascentHandoverDynamicPressure = 1000;
        [Tooltip("The closed loop takes over at this altitude at the latest (the only rule without air), m.")]
        [SerializeField] double _ascentHandoverAltitude = 100000;
        [SerializeField] double _ascentAzimuthDegrees = 90;
        [SerializeField] double _ascentMaxAccelerationG = 4;
        [Tooltip("The max-Q throttle bucket keeps the dynamic pressure under this, Pa.")]
        [SerializeField] double _ascentMaxDynamicPressure = 40000;
        [SerializeField] double _ascentJettisonAltitude = 110000;
        [Tooltip("The fairing goes once the dynamic pressure is below this (and above the jettison altitude), Pa.")]
        [SerializeField] double _ascentJettisonDynamicPressure = 10;
        [Tooltip("The orbit is reached when the periapsis is within this of the target and the engines have stopped, m.")]
        [SerializeField] double _ascentOrbitTolerance = 5000;
        [Tooltip("The commanded direction is never more than this from the nose, degrees: the kick and the closed-loop hand-over turn at a bounded rate, with a bounded gimbal side load (the stack's bending).")]
        [SerializeField] double _ascentSteeringErrorLimitDegrees = 3;
        [Tooltip("On the pad the clamps release once the thrust-to-weight reaches this (or the engines are fully spooled).")]
        [SerializeField] double _ascentReleaseThrustToWeight = 1.2;
        [Tooltip("The max-Q bucket starts throttling down at this fraction of the dynamic-pressure limit, 0-1.")]
        [SerializeField] double _ascentBucketStart = 0.8;
        [Tooltip("While burning, a periapsis this close to the target cuts the engines off, m.")]
        [SerializeField] double _ascentCutoffMargin = 500;
        [Tooltip("The closed loop's time-to-go floor, s (its gains grow as 1/t_go^2 near cut-off).")]
        [SerializeField] double _ascentMinTimeToGo = 5;
        [Tooltip("The lift-off thrust-to-weight the default kick is tuned at (LV-1's); a design's kick scales with its excess thrust-to-weight over this (Core's AscentKick.Derived); the Unity mirror test pins it to LV-1's analysed lift-off T/W.")]
        [SerializeField] double _ascentKickReferenceThrustToWeight = 1.44;

        /// <summary>The lift-off thrust-to-weight the default kick is tuned at (<see cref="Spatium.Core.Flight.AscentKick.Derived"/>; pinned to LV-1's analysed lift-off T/W by <c>Lv1AssetMirrorTests</c>).</summary>
        public double AscentKickReferenceThrustToWeight => _ascentKickReferenceThrustToWeight;

        public Spatium.Core.Flight.AscentParameters AscentProgram => new Spatium.Core.Flight.AscentParameters(
            targetAltitude: _ascentTargetAltitude,
            pitchOverSpeed: _ascentPitchOverSpeed,
            pitchKick: _ascentPitchKickDegrees * Spatium.Core.Math.MathD.DegreesToRadians,
            handoverDynamicPressure: _ascentHandoverDynamicPressure,
            handoverAltitude: _ascentHandoverAltitude,
            launchAzimuth: _ascentAzimuthDegrees * Spatium.Core.Math.MathD.DegreesToRadians,
            maxAcceleration: _ascentMaxAccelerationG * Spatium.Core.Math.PhysicalConstants.StandardGravity,
            maxDynamicPressure: _ascentMaxDynamicPressure,
            jettisonAltitude: _ascentJettisonAltitude,
            jettisonDynamicPressure: _ascentJettisonDynamicPressure,
            orbitTolerance: _ascentOrbitTolerance,
            steeringErrorLimit: _ascentSteeringErrorLimitDegrees * Spatium.Core.Math.MathD.DegreesToRadians,
            releaseThrustToWeight: _ascentReleaseThrustToWeight,
            bucketStart: _ascentBucketStart,
            cutoffMargin: _ascentCutoffMargin,
            minTimeToGo: _ascentMinTimeToGo);

        public float ThrottleRatePerSecond => _throttleRatePerSecond;
        public float FineControlScale => _fineControlScale;
    }
}

using Spatium.Core.Flight;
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
        [Tooltip("Past max-Q, the zero-angle-of-attack gravity turn hands over to powered guidance below this dynamic pressure, Pa.")]
        [SerializeField] double _ascentHandoverDynamicPressure = 1000;
        [Tooltip("Powered guidance takes over at this altitude at the latest (the only rule without air), m.")]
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
        [Tooltip("The commanded direction is never more than this from the nose, degrees: the kick and the hand-over to powered guidance turn at a bounded rate, with a bounded gimbal side load (the stack's bending).")]
        [SerializeField] double _ascentSteeringErrorLimitDegrees = 3;
        [Tooltip("On the pad the clamps release once the thrust-to-weight reaches this (or the engines are fully spooled).")]
        [SerializeField] double _ascentReleaseThrustToWeight = 1.2;
        [Tooltip("The max-Q bucket starts throttling down at this fraction of the dynamic-pressure limit, 0-1.")]
        [SerializeField] double _ascentBucketStart = 0.8;
        [Header("Powered guidance after the hand-over (UPFG-lite, flight-dynamics brief §A)")]
        [Tooltip("Direct: burn straight into the circular orbit. (Auto and ViaApoapsis are not built yet: keep Direct.)")]
        [SerializeField] InsertionMode _ascentInsertionMode = InsertionMode.Direct;
        [Tooltip("The free-radius insertion never cuts off below this altitude, m (the atmosphere's top + 10 km).")]
        [SerializeField] double _ascentSafeAltitude = 150000;
        [Tooltip("Below this time-to-go the guidance stops correcting and holds its steering to cut-off, s.")]
        [SerializeField] double _ascentFreezeTime = 4;
        [Tooltip("A guidance cycle converges when its time-to-go changes by less than this fraction ...")]
        [SerializeField] double _ascentConvergenceTolerance = 0.01;
        [Tooltip("... for this many cycles in a row; only then does the vehicle steer on it.")]
        [SerializeField] int _ascentConvergedCycles = 3;
        [Tooltip("Auto insertion: unconverged this long after starting afresh, the free-radius mode latches, s.")]
        [SerializeField] double _guidanceUnconvergedTimeout = 5;
        [Tooltip("Auto insertion: this many cycles of growing time-to-go latch the free-radius mode.")]
        [SerializeField] int _guidanceMaxGrowingCycles = 10;
        [Tooltip("Converged cycles needed again after an ignition.")]
        [SerializeField] int _guidancePostIgnitionCycles = 2;
        [Tooltip("Unconverged this long after the hand-over or an ignition, the ascent program lets go (GuidanceDidNotConverge), s.")]
        [SerializeField] double _guidanceConvergenceTimeout = 10;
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
            insertionMode: _ascentInsertionMode,
            safeAltitude: _ascentSafeAltitude,
            freezeTime: _ascentFreezeTime,
            convergenceTolerance: _ascentConvergenceTolerance,
            convergedCycles: _ascentConvergedCycles,
            tuning: new Spatium.Core.Flight.GuidanceTuning(_guidanceUnconvergedTimeout, _guidanceMaxGrowingCycles, _guidancePostIgnitionCycles,
                _guidanceConvergenceTimeout));

        public float ThrottleRatePerSecond => _throttleRatePerSecond;
        public float FineControlScale => _fineControlScale;
    }
}

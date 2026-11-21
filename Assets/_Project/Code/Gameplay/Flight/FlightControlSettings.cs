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
        [Tooltip("One arrow press moves the landing site this far in APPROACH, m (planning UX §7.5) …")]
        [SerializeField] double _redesignationStep = 100.0;
        [Tooltip("… and this far with Alt held, m.")]
        [SerializeField] double _redesignationCoarseStep = 500.0;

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

        [Header("EXEC, node execution (flight-dynamics brief §B; Core's NodeExecutionSettings)")]
        [Tooltip("ORIENT is done within this of the node vector, degrees (brief: 0.1°) ...")]
        [SerializeField] double _execReadyAttitudeErrorDegrees = 0.1;
        [Tooltip("... turning slower than this, rad/s (brief: 0.005).")]
        [SerializeField] double _execReadyAngularRate = 0.005;
        [Tooltip("WAIT coasts on rails only once turning slower than this, rad/s.")]
        [SerializeField] double _execCoastAngularRate = 2e-5;
        [Tooltip("In WAIT, back to ORIENT past this error, degrees.")]
        [SerializeField] double _execReorientErrorDegrees = 1.0;
        [Tooltip("Under thrust, an error past this cuts the engine (attitude lost), degrees.")]
        [SerializeField] double _execAttitudeLostDegrees = 10.0;
        [Tooltip("Burns of at least this Δv cut off on the planned orbital energy, m/s (brief §B).")]
        [SerializeField] double _execEnergyCutOffThreshold = 100.0;
        [Tooltip("... when |v̂·û| is at least this (the burn mostly along-track).")]
        [SerializeField] double _execEnergyCutOffAlignment = 0.5;
        [Tooltip("TRIM: the last part of the burn at minimum throttle, s of minimum-throttle acceleration (brief §B step 5).")]
        [SerializeField] double _execTrimTime = 2.0;
        [Tooltip("SETTLE: ullage before ignition, s (0 until RCS exists).")]
        [SerializeField] double _execUllageTime = 0.0;
        [Tooltip("The burn's g-limit, g.")]
        [SerializeField] double _execMaxAccelerationG = 4.0;
        [Tooltip("Thrust must appear within this of opening the throttle, s.")]
        [SerializeField] double _execIgnitionTimeout = 5.0;
        [Tooltip("A residual at or under this is DONE and the node leaves the plan, m/s (UX §3.5).")]
        [SerializeField] double _execDoneResidual = 0.5;

        [Header("DESCENT (flight-dynamics brief §D; Core's DescentSettings)")]
        [SerializeField] double _descentHighGateHeight = 2000.0;
        [SerializeField] double _descentHighGateUprange = 4000.0;
        [SerializeField] double _descentHighGateHorizontalSpeed = 50.0;
        [SerializeField] double _descentHighGateVerticalSpeed = -30.0;
        [SerializeField] double _descentLowGateHeight = 60.0;
        [SerializeField] double _descentLowGateUprange = 30.0;
        [SerializeField] double _descentLowGateHorizontalSpeed = 2.0;
        [SerializeField] double _descentLowGateVerticalSpeed = -2.0;
        [Tooltip("APPROACH's tilt limit, degrees (brief: 45°).")]
        [SerializeField] double _descentApproachMaxTiltDegrees = 45.0;
        [Tooltip("Engage with periapsis below this above the datum, m (UX: descent_engage_pe_m) ...")]
        [SerializeField] double _descentEngagePeriapsisAltitude = 30000.0;
        [Tooltip("... or already below this, m.")]
        [SerializeField] double _descentEngageAltitude = 15000.0;
        [SerializeField] double _descentMinimumThrustToWeight = 1.3;
        [Tooltip("Δv needed = the free-fall ground speed × (1 + this).")]
        [SerializeField] double _descentDeltaVMargin = 0.15;
        [Tooltip("BRAKING's nominal throttle: PDI is timed so braking at it meets the gate (Apollo's 10 % margin).")]
        [SerializeField] double _descentBrakingThrottle = 0.90;
        [Tooltip("A gate counts as reached under this time-to-go, s.")]
        [SerializeField] double _descentGateArrivalTime = 2.0;
        [SerializeField] double _descentTerminalUpperRate = 1.5;
        [SerializeField] double _descentTerminalLowerRate = 1.0;
        [SerializeField] double _descentTerminalRateSwitchAltitude = 15.0;
        [SerializeField] double _descentTerminalVerticalTimeConstant = 1.0;
        [SerializeField] double _descentTerminalHorizontalTimeConstant = 3.0;
        [SerializeField] double _descentTerminalMaxTiltDegrees = 15.0;
        [Tooltip("Descent-rate trim per throttle-key click in TERMINAL, m/s (UX §7.5).")]
        [SerializeField] double _descentTrimStep = 0.5;
        [Tooltip("A pad stroke past this is contact: the engine is cut, m.")]
        [SerializeField] double _descentContactStroke = 0.02;
        [SerializeField] double _descentLegDeployLead = 30.0;
        [SerializeField] double _descentActiveLead = 120.0;
        [SerializeField] double _descentSaturationAbort = 3.0;
        [SerializeField] double _descentPdiRefresh = 10.0;
        [SerializeField] double _descentPdiScanStep = 2.0;
        [Tooltip("BRAKING (constant-throttle UPFG to the high gate): a cycle converges under this |Δt_go|/t_go ...")]
        [SerializeField] double _descentBrakingConvergenceTolerance = 0.01;
        [Tooltip("... for this many cycles in a row.")]
        [SerializeField] int _descentBrakingConvergedCycles = 3;
        [Tooltip("At most this many cycles to converge a solution at one state (PDI prediction, ARMED hold).")]
        [SerializeField] int _descentBrakingSolveCycles = 20;
        [Tooltip("Steering and throttle held for the last this many seconds before the gate, s.")]
        [SerializeField] double _descentBrakingFreezeTime = 10.0;
        [Tooltip("The downrange throttle trim stops this long before the gate, s.")]
        [SerializeField] double _descentBrakingTrimUntil = 30.0;
        [Tooltip("The trim's largest throttle change, fraction of full per second.")]
        [SerializeField] double _descentBrakingTrimRate = 0.05;
        [SerializeField] double _descentRedesignationRange = 1000.0;
        [SerializeField] double _descentRedesignationFloor = 500.0;
        [Tooltip("Below this radar altitude a flying DESCENT holds warp at x1, m.")]
        [SerializeField] double _descentRealTimeBelow = 500.0;
        [Tooltip("The landing site's slope is sampled over this radius (the lander's footprint), m.")]
        [SerializeField] double _siteFootprintRadius = 5.5;

        const double Degree = Spatium.Core.Math.MathD.DegreesToRadians;

        /// <summary>EXEC's tunables (Core's <c>NodeExecutionSettings</c>).</summary>
        public NodeExecutionSettings NodeExecution => new NodeExecutionSettings(
            _execReadyAttitudeErrorDegrees * Degree, _execReadyAngularRate, _execCoastAngularRate, _execReorientErrorDegrees * Degree,
            _execAttitudeLostDegrees * Degree, _execEnergyCutOffThreshold, _execEnergyCutOffAlignment, _execTrimTime, _execUllageTime,
            _execMaxAccelerationG * Spatium.Core.Math.PhysicalConstants.StandardGravity, _execIgnitionTimeout, _execDoneResidual);

        /// <summary>DESCENT's tunables (Core's <c>DescentSettings</c>).</summary>
        public DescentSettings Descent => new DescentSettings(
            new DescentGate(_descentHighGateHeight, _descentHighGateUprange, _descentHighGateHorizontalSpeed, _descentHighGateVerticalSpeed,
                _descentApproachMaxTiltDegrees * Degree),
            new DescentGate(_descentLowGateHeight, _descentLowGateUprange, _descentLowGateHorizontalSpeed, _descentLowGateVerticalSpeed,
                _descentApproachMaxTiltDegrees * Degree),
            _descentEngagePeriapsisAltitude, _descentEngageAltitude, _descentMinimumThrustToWeight, _descentDeltaVMargin, _descentBrakingThrottle,
            _descentGateArrivalTime,
            new DescentTerminal(_descentTerminalUpperRate, _descentTerminalLowerRate, _descentTerminalRateSwitchAltitude, _descentTerminalVerticalTimeConstant,
                _descentTerminalHorizontalTimeConstant, _descentTerminalMaxTiltDegrees * Degree, _descentTrimStep, _descentContactStroke),
            new DescentTimings(_descentLegDeployLead, _descentActiveLead, _descentSaturationAbort, _descentPdiRefresh, _descentPdiScanStep),
            new BrakingGuidanceSettings(_descentBrakingConvergenceTolerance, _descentBrakingConvergedCycles, _descentBrakingSolveCycles,
                _descentBrakingFreezeTime, _descentBrakingTrimUntil, _descentBrakingTrimRate),
            _descentRedesignationRange, _descentRedesignationFloor, _descentRealTimeBelow);

        /// <summary>The landing site's footprint radius for its slope read-out, m.</summary>
        public double SiteFootprintRadius => _siteFootprintRadius;

        public float ThrottleRatePerSecond => _throttleRatePerSecond;
        public float FineControlScale => _fineControlScale;
        public double RedesignationStep => _redesignationStep;
        public double RedesignationCoarseStep => _redesignationCoarseStep;
    }
}

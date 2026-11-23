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
        [Tooltip("Bank keys (Q/E) in the entry hold: one press steps the commanded bank this far, deg (UX return-and-entry §9.3) …")]
        [SerializeField] double _bankStepDegrees = 5.0;
        [Tooltip("… and held longer than this, s …")]
        [SerializeField] float _bankHoldDelay = 0.4f;
        [Tooltip("… it rolls at this rate, deg/s.")]
        [SerializeField] double _bankRateDegrees = 15.0;
        [Tooltip("A parachute press outside the envelope asks again for this long, s (UX return-and-entry §10.1, the §3 rule-4 pattern).")]
        [SerializeField] float _chuteConfirmSeconds = 2f;
        [Tooltip("Alt+B steps the dead-band through these after AUTO, deg, then back to AUTO (UX living-vehicle §4: 0.5, 0.1 TIGHT, 5.0 WIDE).")]
        [SerializeField] double[] _deadBandStepsDegrees = { 0.5, 0.1, 5.0 };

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
        [Tooltip("The attitude command turns no faster than this while the ascent flies, degrees/s (flight-dynamics brief M5 finding 1: the gimbals' side force bends the stack).")]
        [SerializeField] double _ascentMaxSlewRateDegrees = 1.0;
        [Tooltip("... and the attitude controller asks for no more angular acceleration than this, degrees/s².")]
        [SerializeField] double _ascentMaxAngularAccelerationDegrees = 0.5;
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
                _guidanceConvergenceTimeout),
            attitudeLimits: new Spatium.Core.Flight.AttitudeLimits(_ascentMaxSlewRateDegrees * Spatium.Core.Math.MathD.DegreesToRadians,
                _ascentMaxAngularAccelerationDegrees * Spatium.Core.Math.MathD.DegreesToRadians));

        // The EXEC and DESCENT fields start from Core's design values (one home per number: the asset may override them; the code does
        // not repeat them).
        static readonly NodeExecutionSettings CoreExec = NodeExecutionSettings.Default;
        static readonly DescentSettings CoreDescent = DescentSettings.Default;
        const double Degree = Spatium.Core.Math.MathD.DegreesToRadians;
        const double G0 = Spatium.Core.Math.PhysicalConstants.StandardGravity;

        [Header("EXEC, node execution (flight-dynamics brief §B; Core's NodeExecutionSettings)")]
        [Tooltip("ORIENT is done within this of the node vector, degrees (brief: 0.1°) ...")]
        [SerializeField] double _execReadyAttitudeErrorDegrees = CoreExec.ReadyAttitudeError / Degree;
        [Tooltip("... turning slower than this, rad/s (brief: 0.005).")]
        [SerializeField] double _execReadyAngularRate = CoreExec.ReadyAngularRate;
        [Tooltip("WAIT coasts on rails only once turning slower than this, rad/s.")]
        [SerializeField] double _execCoastAngularRate = CoreExec.CoastAngularRate;
        [Tooltip("... and only while the error plus the spin carried to ignition stays under this fraction of the ready gate (0-1).")]
        [SerializeField] double _execCoastMargin = CoreExec.CoastMargin;
        [Tooltip("EXEC steers along the remaining Δv until this much thrusting time is left, then holds its direction to cut-off, s.")]
        [SerializeField] double _execSteerFreezeTime = CoreExec.SteerFreezeTime;
        [Tooltip("In WAIT, back to ORIENT past this error, degrees.")]
        [SerializeField] double _execReorientErrorDegrees = CoreExec.ReorientError / Degree;
        [Tooltip("Under thrust, an error past this cuts the engine (attitude lost), degrees.")]
        [SerializeField] double _execAttitudeLostDegrees = CoreExec.AttitudeLostError / Degree;
        [Tooltip("Burns of at least this Δv cut off on the planned orbital energy, m/s (brief §B).")]
        [SerializeField] double _execEnergyCutOffThreshold = CoreExec.EnergyCutOffThreshold;
        [Tooltip("... when |v̂·û| is at least this (the burn mostly along-track).")]
        [SerializeField] double _execEnergyCutOffAlignment = CoreExec.EnergyCutOffAlignment;
        [Tooltip("TRIM: the last part of the burn at minimum throttle, s of minimum-throttle acceleration (brief §B step 5).")]
        [SerializeField] double _execTrimTime = CoreExec.TrimTime;
        [Tooltip("SETTLE: ullage before ignition, s (0 until RCS exists).")]
        [SerializeField] double _execUllageTime = CoreExec.UllageTime;
        [Tooltip("The burn's g-limit, g.")]
        [SerializeField] double _execMaxAccelerationG = CoreExec.MaxAcceleration / G0;
        [Tooltip("Thrust must appear within this of opening the throttle, s.")]
        [SerializeField] double _execIgnitionTimeout = CoreExec.IgnitionTimeout;
        [Tooltip("A residual at or under this is DONE and the node leaves the plan, m/s (UX §3.5).")]
        [SerializeField] double _execDoneResidual = CoreExec.DoneResidual;
        [Tooltip("Engage-by: EXEC must be engaged the turn time plus this before ignition, s (UX return-and-entry §4).")]
        [SerializeField] double _execEngageMargin = CoreExec.EngageMargin;

        [Header("DESCENT (flight-dynamics brief §D; Core's DescentSettings)")]
        [SerializeField] double _descentHighGateHeight = CoreDescent.HighGate.Height;
        [SerializeField] double _descentHighGateUprange = CoreDescent.HighGate.Uprange;
        [SerializeField] double _descentHighGateHorizontalSpeed = CoreDescent.HighGate.HorizontalSpeed;
        [SerializeField] double _descentHighGateVerticalSpeed = CoreDescent.HighGate.VerticalSpeed;
        [SerializeField] double _descentLowGateHeight = CoreDescent.LowGate.Height;
        [SerializeField] double _descentLowGateUprange = CoreDescent.LowGate.Uprange;
        [SerializeField] double _descentLowGateHorizontalSpeed = CoreDescent.LowGate.HorizontalSpeed;
        [SerializeField] double _descentLowGateVerticalSpeed = CoreDescent.LowGate.VerticalSpeed;
        [Tooltip("APPROACH's tilt limit, degrees (brief: 45°).")]
        [SerializeField] double _descentApproachMaxTiltDegrees = CoreDescent.LowGate.MaxTilt / Degree;
        [Tooltip("Engage with periapsis below this above the datum, m (UX: descent_engage_pe_m) ...")]
        [SerializeField] double _descentEngagePeriapsisAltitude = CoreDescent.EngagePeriapsisAltitude;
        [Tooltip("... or already below this, m.")]
        [SerializeField] double _descentEngageAltitude = CoreDescent.EngageAltitude;
        [SerializeField] double _descentMinimumThrustToWeight = CoreDescent.MinimumThrustToWeight;
        [Tooltip("Δv needed = the free-fall ground speed × (1 + this).")]
        [SerializeField] double _descentDeltaVMargin = CoreDescent.DeltaVMargin;
        [Tooltip("BRAKING's nominal throttle: PDI is timed so braking at it meets the gate (Apollo's 10 % margin).")]
        [SerializeField] double _descentBrakingThrottle = CoreDescent.BrakingThrottle;
        [Tooltip("A gate counts as reached under this time-to-go, s.")]
        [SerializeField] double _descentGateArrivalTime = CoreDescent.GateArrivalTime;
        [Tooltip("APPROACH's time-to-go never falls under this, s (brief: 1 s).")]
        [SerializeField] double _descentMinimumTimeToGo = CoreDescent.MinimumTimeToGo;
        [Tooltip("The PDI scan takes a bracket only with the predicted cut-off within this arc of the gate, degrees.")]
        [SerializeField] double _descentPdiBracketArcDegrees = CoreDescent.PdiBracketArc / Degree;
        [Tooltip("The landing azimuth DESCENT holds: the wings' booms this far in azimuth from the Sun, deg (90: square to it, the best surface power).")]
        [SerializeField] double _descentLandingBoomFromSunDegrees = CoreDescent.LandingBoomFromSun / Degree;
        [SerializeField] double _descentTerminalUpperRate = CoreDescent.Terminal.UpperRate;
        [SerializeField] double _descentTerminalLowerRate = CoreDescent.Terminal.LowerRate;
        [SerializeField] double _descentTerminalRateSwitchAltitude = CoreDescent.Terminal.RateSwitchAltitude;
        [SerializeField] double _descentTerminalVerticalTimeConstant = CoreDescent.Terminal.VerticalTimeConstant;
        [SerializeField] double _descentTerminalHorizontalTimeConstant = CoreDescent.Terminal.HorizontalTimeConstant;
        [SerializeField] double _descentTerminalMaxTiltDegrees = CoreDescent.Terminal.MaxTilt / Degree;
        [Tooltip("Descent-rate trim per throttle-key click in TERMINAL, m/s (UX §7.5).")]
        [SerializeField] double _descentTrimStep = CoreDescent.Terminal.TrimStep;
        [Tooltip("A pad stroke past this is contact: the engine is cut, m.")]
        [SerializeField] double _descentContactStroke = CoreDescent.Terminal.ContactStroke;
        [Tooltip("The trimmed descent rate never goes under this, m/s down (TERMINAL never climbs).")]
        [SerializeField] double _descentTerminalMinimumRate = CoreDescent.Terminal.MinimumDescentRate;
        [SerializeField] double _descentLegDeployLead = CoreDescent.Timings.LegDeployLead;
        [SerializeField] double _descentActiveLead = CoreDescent.Timings.ActiveLead;
        [SerializeField] double _descentSaturationAbort = CoreDescent.Timings.SaturationAbort;
        [SerializeField] double _descentPdiRefresh = CoreDescent.Timings.PdiRefresh;
        [SerializeField] double _descentPdiScanStep = CoreDescent.Timings.PdiScanStep;
        [Tooltip("The PDI scan's coarse pass over the orbit, s; the fine scan then runs only over its bracket.")]
        [SerializeField] double _descentPdiCoarseScanStep = CoreDescent.Timings.PdiCoarseScanStep;
        [Tooltip("The PDI and periapsis scans' reach on an open orbit (no period), s.")]
        [SerializeField] double _descentOpenOrbitHorizon = CoreDescent.Timings.OpenOrbitHorizon;
        [Tooltip("The periapsis scan's step when DESCENT picks the site on the ground track, s.")]
        [SerializeField] double _descentTrackScanStep = CoreDescent.Timings.TrackScanStep;
        [Tooltip("BRAKING (constant-throttle UPFG to the high gate): a cycle converges under this |Δt_go|/t_go ...")]
        [SerializeField] double _descentBrakingConvergenceTolerance = CoreDescent.Braking.ConvergenceTolerance;
        [Tooltip("... for this many cycles in a row.")]
        [SerializeField] int _descentBrakingConvergedCycles = CoreDescent.Braking.ConvergedCycles;
        [Tooltip("At most this many cycles to converge a solution at one state (PDI prediction, ARMED hold).")]
        [SerializeField] int _descentBrakingSolveCycles = CoreDescent.Braking.SolveCycles;
        [Tooltip("Steering and throttle held for the last this many seconds before the gate, s.")]
        [SerializeField] double _descentBrakingFreezeTime = CoreDescent.Braking.FreezeTime;
        [Tooltip("The downrange throttle trim stops this long before the gate, s.")]
        [SerializeField] double _descentBrakingTrimUntil = CoreDescent.Braking.TrimUntil;
        [Tooltip("The trim's largest throttle change, fraction of full per second.")]
        [SerializeField] double _descentBrakingTrimRate = CoreDescent.Braking.TrimRate;
        [Tooltip("BRAKING gives up (site unreachable) after this many cycles in a row with a non-finite or negative time-to-go.")]
        [SerializeField] int _descentBrakingDivergedCycles = CoreDescent.Braking.DivergedCycles;
        [SerializeField] double _descentRedesignationRange = CoreDescent.RedesignationRange;
        [SerializeField] double _descentRedesignationFloor = CoreDescent.RedesignationFloor;
        [Tooltip("Below this radar altitude a flying DESCENT holds warp at x1, m.")]
        [SerializeField] double _descentRealTimeBelow = CoreDescent.RealTimeBelow;
        [Tooltip("The landing site's slope is sampled over this radius (the lander's footprint), m.")]
        [SerializeField] double _siteFootprintRadius = 5.5;

        /// <summary>EXEC's tunables (Core's <c>NodeExecutionSettings</c>).</summary>
        public NodeExecutionSettings NodeExecution => new NodeExecutionSettings(
            _execReadyAttitudeErrorDegrees * Degree, _execReadyAngularRate, _execCoastAngularRate, _execReorientErrorDegrees * Degree,
            _execAttitudeLostDegrees * Degree, _execEnergyCutOffThreshold, _execEnergyCutOffAlignment, _execTrimTime, _execUllageTime,
            _execMaxAccelerationG * G0, _execIgnitionTimeout, _execDoneResidual, _execCoastMargin, _execSteerFreezeTime, _execEngageMargin);

        /// <summary>
        /// DESCENT's tunables (Core's <c>DescentSettings</c>). The braking corrector's tuning (unconverged timeout, growing-cycle latch,
        /// post-ignition cycles) is Core's default (<c>GuidanceTuning.Default</c>), not this asset's ascent tuning.
        /// </summary>
        public DescentSettings Descent => new DescentSettings(
            new DescentGate(_descentHighGateHeight, _descentHighGateUprange, _descentHighGateHorizontalSpeed, _descentHighGateVerticalSpeed,
                _descentApproachMaxTiltDegrees * Degree),
            new DescentGate(_descentLowGateHeight, _descentLowGateUprange, _descentLowGateHorizontalSpeed, _descentLowGateVerticalSpeed,
                _descentApproachMaxTiltDegrees * Degree),
            _descentEngagePeriapsisAltitude, _descentEngageAltitude, _descentMinimumThrustToWeight, _descentDeltaVMargin, _descentBrakingThrottle,
            _descentGateArrivalTime,
            new DescentTerminal(_descentTerminalUpperRate, _descentTerminalLowerRate, _descentTerminalRateSwitchAltitude, _descentTerminalVerticalTimeConstant,
                _descentTerminalHorizontalTimeConstant, _descentTerminalMaxTiltDegrees * Degree, _descentTrimStep, _descentContactStroke,
                _descentTerminalMinimumRate),
            new DescentTimings(_descentLegDeployLead, _descentActiveLead, _descentSaturationAbort, _descentPdiRefresh, _descentPdiScanStep,
                _descentOpenOrbitHorizon, _descentTrackScanStep, _descentPdiCoarseScanStep),
            new BrakingGuidanceSettings(_descentBrakingConvergenceTolerance, _descentBrakingConvergedCycles, _descentBrakingSolveCycles,
                _descentBrakingFreezeTime, _descentBrakingTrimUntil, _descentBrakingTrimRate, _descentBrakingDivergedCycles, CoreDescent.Braking.Tuning),
            _descentRedesignationRange, _descentRedesignationFloor, _descentRealTimeBelow, _descentMinimumTimeToGo, _descentPdiBracketArcDegrees * Degree,
            _descentLandingBoomFromSunDegrees * Degree);

        static readonly StagingSettings CoreStaging = StagingSettings.Default;

        [Header("Staging rules (UX return-and-entry §3; Core's StagingSettings)")]
        [Tooltip("After an ignition or separation, SPACE is ignored at least this long, s ...")]
        [SerializeField] double _stagingMinimumLockout = CoreStaging.MinimumLockout;
        [Tooltip("... or the spool time of the engines just lit plus this, s.")]
        [SerializeField] double _stagingSpoolMargin = CoreStaging.SpoolMargin;
        [Tooltip("Dropping a firing stage needs a second SPACE within this, s ...")]
        [SerializeField] double _stagingConfirmWindow = CoreStaging.ConfirmWindow;
        [Tooltip("... when it holds more than this fraction of its propellant (0-1).")]
        [SerializeField] double _stagingFiringPropellantFraction = CoreStaging.FiringPropellantFraction;

        /// <summary>
        /// The staging rules' tunables (Core's <c>StagingSettings</c>); the lift-off release thrust-to-weight is the ascent's clamp-release
        /// field above — one home for the number (M5 brief §A).
        /// </summary>
        public StagingSettings Staging => new StagingSettings(_stagingMinimumLockout, _stagingSpoolMargin, _stagingConfirmWindow,
            _stagingFiringPropellantFraction, _ascentReleaseThrustToWeight);

        /// <summary>The landing site's footprint radius for its slope read-out, m.</summary>
        public double SiteFootprintRadius => _siteFootprintRadius;

        public float ThrottleRatePerSecond => _throttleRatePerSecond;

        /// <summary>The dead-bands Alt+B steps through after AUTO, rad.</summary>
        public double DeadBandStep(int index) => _deadBandStepsDegrees[index] * System.Math.PI / 180.0;

        public int DeadBandSteps => _deadBandStepsDegrees?.Length ?? 0;
        public float FineControlScale => _fineControlScale;
        public double BankStep => _bankStepDegrees * System.Math.PI / 180.0;
        public float BankHoldDelay => _bankHoldDelay;
        public double BankRate => _bankRateDegrees * System.Math.PI / 180.0;
        public float ChuteConfirmSeconds => _chuteConfirmSeconds;
        public double RedesignationStep => _redesignationStep;
        public double RedesignationCoarseStep => _redesignationCoarseStep;

        static readonly SurfaceAscentSettings CoreSurface = SurfaceAscentSettings.Default;
        static readonly EntryGuidanceSettings CoreEntry = EntryGuidanceSettings.Default;
        static readonly Spatium.Core.Planning.ReturnPlanningSettings CoreReturn = Spatium.Core.Planning.ReturnPlanningSettings.Default;

        [Header("Lunar ASCENT from a surface (M5 brief §A; Core's SurfaceAscentSettings — the release T/W is the staging rules')")]
        [Tooltip("Vertical rise after the release, s.")]
        [SerializeField] double _surfaceRiseTime = CoreSurface.RiseTime;
        [Tooltip("PITCH hands to GUIDED with the nose this close to the guidance's direction, degrees.")]
        [SerializeField] double _surfacePitchAlignmentDegrees = CoreSurface.PitchAlignment / Degree;
        [Tooltip("Insertion (periapsis) above the datum, m ...")]
        [SerializeField] double _surfaceInsertionAltitude = CoreSurface.InsertionAltitude;
        [Tooltip("... of an orbit with this apoapsis, circularised there by a proposed node, m.")]
        [SerializeField] double _surfaceApoapsisAltitude = CoreSurface.ApoapsisAltitude;
        [Tooltip("The guidance holds its steering for the last this many seconds, s.")]
        [SerializeField] double _surfaceFreezeTime = CoreSurface.FreezeTime;
        [Tooltip("A guidance cycle converges under this |dt_go|/t_go ...")]
        [SerializeField] double _surfaceConvergenceTolerance = CoreSurface.ConvergenceTolerance;
        [Tooltip("... for this many cycles in a row.")]
        [SerializeField] int _surfaceConvergedCycles = CoreSurface.ConvergedCycles;
        [Tooltip("The plane rule's sense: Prograde (the producer's default) or Retrograde.")]
        [SerializeField] AscentPlaneSense _surfacePlaneSense = CoreSurface.Sense;
        [Tooltip("The plane is aimed at the return asymptote this long after lift-off, s.")]
        [SerializeField] double _surfaceTeiDelay = CoreSurface.TeiDelay;
        [Header("ENTRY guidance (M5 brief §D; Core's EntryGuidanceSettings)")]
        [Tooltip("CAPTURE at this drag, g.")]
        [SerializeField] double _entryCaptureAccelerationG = CoreEntry.CaptureAcceleration / G0;
        [Tooltip("CAPTURE flies lift up this long while the estimates settle, s.")]
        [SerializeField] double _entryEstimateSettle = CoreEntry.EstimateSettle;
        [Tooltip("The L/D and ballistic-coefficient estimates' filter, s.")]
        [SerializeField] double _entryEstimateTimeConstant = CoreEntry.EstimateTimeConstant;
        [Tooltip("The predictor-corrector solves this often, s.")]
        [SerializeField] double _entrySolvePeriod = CoreEntry.SolvePeriod;
        [Tooltip("The predictor's RK4 step, s ...")]
        [SerializeField] double _entryPredictorStep = CoreEntry.PredictorStep;
        [Tooltip("... and its step bound per prediction.")]
        [SerializeField] int _entryMaxPredictorSteps = CoreEntry.MaxPredictorSteps;
        [Tooltip("Secant iterations per solve.")]
        [SerializeField] int _entryCorrectorIterations = CoreEntry.CorrectorIterations;
        [Tooltip("The bank profile's end value at the final speed, degrees.")]
        [SerializeField] double _entryFinalBankDegrees = CoreEntry.FinalBank / Degree;
        [Tooltip("The profile ends (FINAL begins) at this air speed, m/s.")]
        [SerializeField] double _entryFinalSpeed = CoreEntry.FinalSpeed;
        [Tooltip("The prediction ends at this altitude (the drogues'), m.")]
        [SerializeField] double _entryEndAltitude = CoreEntry.EndAltitude;
        [Tooltip("The bank magnitude's upper bound, degrees.")]
        [SerializeField] double _entryMaxBankDegrees = CoreEntry.MaxBank / Degree;
        [Tooltip("The g-limiter: above this the bank moves toward lift up, g.")]
        [SerializeField] double _entryAccelerationLimitG = CoreEntry.AccelerationLimit / G0;
        [Tooltip("The bank command's rate limit, degrees/s.")]
        [SerializeField] double _entryBankRateDegrees = CoreEntry.BankRate / Degree;
        [Tooltip("The reversal dead-band on the heading error at 2 km/s and below, degrees ...")]
        [SerializeField] double _entryReversalDeadbandLowDegrees = CoreEntry.ReversalDeadbandLow / Degree;
        [Tooltip("... and at 11 km/s, degrees.")]
        [SerializeField] double _entryReversalDeadbandHighDegrees = CoreEntry.ReversalDeadbandHigh / Degree;
        [Tooltip("A predicted exit counts as this much extra range, m.")]
        [SerializeField] double _entryExitPenalty = CoreEntry.ExitPenalty;
        [Tooltip("SPIN: the body-axis roll rate, degrees/s.")]
        [SerializeField] double _entrySpinRateDegrees = CoreEntry.SpinRate / Degree;
        [Tooltip("PREP: the shield counts as forward within this of the flow, degrees.")]
        [SerializeField] double _entryShieldAlignmentDegrees = CoreEntry.ShieldAlignment / Degree;
        [Tooltip("The footprint's middle bank: BACKUP holds it; an engage inside the interface with no aim aims where it lands, degrees.")]
        [SerializeField] double _entryNominalBankDegrees = CoreEntry.NominalBank / Degree;
        [Tooltip("BACKUP: climbing above this air speed, lift down, m/s.")]
        [SerializeField] double _entryBackupSkipSpeed = CoreEntry.BackupSkipSpeed;
        [Header("Return planning (M5 brief §B; Core's ReturnPlanningSettings)")]
        [Tooltip("The planning default TEI -> EI, days.")]
        [SerializeField] double _returnTimeDays = CoreReturn.ReturnTime / 86400.0;
        [Tooltip("The entry angle the planners aim at, degrees.")]
        [SerializeField] double _returnFlightPathAngleDegrees = CoreReturn.TargetFlightPathAngle / Degree;
        [Tooltip("A proposed burn is at least this far ahead, s.")]
        [SerializeField] double _returnProposalLead = CoreReturn.ProposalLead;
        [Tooltip("TEI solver iterations.")]
        [SerializeField] int _returnSolverIterations = CoreReturn.SolverIterations;
        [Tooltip("Finite-difference step of the node time, s.")]
        [SerializeField] double _returnTimeStep = CoreReturn.TimeStep;
        [Tooltip("Finite-difference step of a delta-v component, m/s.")]
        [SerializeField] double _returnDeltaVStep = CoreReturn.DeltaVStep;
        [Tooltip("Correction solver iterations.")]
        [SerializeField] int _returnCorrectionIterations = CoreReturn.CorrectionIterations;
        [Tooltip("The solvers stop with the perigee this close, m ...")]
        [SerializeField] double _returnPerigeeTolerance = CoreReturn.PerigeeTolerance;
        [Tooltip("... and the entry time this close, s.")]
        [SerializeField] double _returnTimeTolerance = CoreReturn.TimeTolerance;
        [Tooltip("The first guess's departure orbit altitude, m.")]
        [SerializeField] double _returnDepartureAltitude = CoreReturn.DepartureAltitude;
        [Tooltip("The map's TEI proposal tries return times from this, days (S5 T4 note: 2.5-3.2 d) ...")]
        [SerializeField] double _returnSearchShortestDays = 2.5;
        [Tooltip("... to this, days ...")]
        [SerializeField] double _returnSearchLongestDays = 3.2;
        [Tooltip("... this far apart, days.")]
        [SerializeField] double _returnSearchStepDays = 0.1;
        [Tooltip("A proposed TEI burns no sooner than this from now, s.")]
        [SerializeField] double _returnSearchEarliest = 600.0;
        [Tooltip("A proposed mid-course correction burns this long from now, s.")]
        [SerializeField] double _correctionAfter = 3600.0;

        /// <summary>The map's return proposals: the return times tried, the earliest TEI and the correction's lead (S5 T8: out of the command's code).</summary>
        public ReturnSearch ReturnSearch => new ReturnSearch(_returnSearchShortestDays * 86400.0, _returnSearchLongestDays * 86400.0, _returnSearchStepDays * 86400.0,
            _returnSearchEarliest, _correctionAfter);

        /// <summary>ASCENT-from-a-surface's tunables (Core's <c>SurfaceAscentSettings</c>; the corrector's tuning is Core's default).</summary>
        public SurfaceAscentSettings SurfaceAscent => new SurfaceAscentSettings(_surfaceRiseTime, _surfacePitchAlignmentDegrees * Degree, _surfaceInsertionAltitude,
            _surfaceApoapsisAltitude, _surfaceFreezeTime, _surfaceConvergenceTolerance, _surfaceConvergedCycles, _surfacePlaneSense, _surfaceTeiDelay,
            CoreSurface.Tuning);

        /// <summary>ENTRY's tunables (Core's <c>EntryGuidanceSettings</c>).</summary>
        public EntryGuidanceSettings EntryGuidance => new EntryGuidanceSettings(_entryCaptureAccelerationG * G0, _entryEstimateSettle, _entryEstimateTimeConstant,
            _entrySolvePeriod, _entryPredictorStep, _entryMaxPredictorSteps, _entryCorrectorIterations, _entryFinalBankDegrees * Degree, _entryFinalSpeed,
            _entryEndAltitude, _entryMaxBankDegrees * Degree, _entryAccelerationLimitG * G0, _entryBankRateDegrees * Degree, _entryReversalDeadbandLowDegrees * Degree,
            _entryReversalDeadbandHighDegrees * Degree, _entryExitPenalty, _entrySpinRateDegrees * Degree, _entryShieldAlignmentDegrees * Degree,
            _entryNominalBankDegrees * Degree, _entryBackupSkipSpeed);

        /// <summary>The return planners' tunables (Core's <c>ReturnPlanningSettings</c>).</summary>
        public Spatium.Core.Planning.ReturnPlanningSettings ReturnPlanning => new Spatium.Core.Planning.ReturnPlanningSettings(_returnTimeDays * 86400.0,
            _returnFlightPathAngleDegrees * Degree, _returnProposalLead, _returnSolverIterations, _returnTimeStep, _returnDeltaVStep, _returnCorrectionIterations,
            _returnPerigeeTolerance, _returnTimeTolerance, _returnDepartureAltitude);
    }
}

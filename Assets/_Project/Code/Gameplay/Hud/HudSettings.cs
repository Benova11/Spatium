using UnityEngine;

namespace Spatium.Gameplay.Hud
{
    /// <summary>Tunables of the flight HUD's behaviour (UX spec §2.2, §2.4, §2.5, §2.7). Fade durations are style and live in the USS.</summary>
    [CreateAssetMenu(menuName = "Spatium/Config/HUD", fileName = "HudSettings")]
    public sealed class HudSettings : ScriptableObject
    {
        [Tooltip("Below the body's surface-frame ceiling minus this, the auto frame returns to SRF (m).")]
        [SerializeField] double _frameHysteresis = 2000.0;
        [Tooltip("Seconds without input (throttle 0, no caution) before the HUD recedes.")]
        [SerializeField] float _quietAfterSeconds = 6f;
        [Tooltip("Seconds an advisory stays on the alert line.")]
        [SerializeField] float _advisorySeconds = 5f;
        [Tooltip("Seconds an event caution (e.g. propellant depleted) stays when nothing clears it.")]
        [SerializeField] float _cautionSeconds = 10f;
        [Tooltip("Seconds an event warning that is not sticky (structural failure) stays on the alert line.")]
        [SerializeField] float _eventWarningSeconds = 15f;
        [Tooltip("Terrain altitude is shown below this altitude above the datum (m).")]
        [SerializeField] double _terrainReadoutCeiling = 10000.0;

        [Header("Air data (spec §2.7, M2)")]
        [Tooltip("Below this Mach number the read-out shows a dash (no meaningful air-relative speed).")]
        [SerializeField] double _minimumMach = 0.05;
        [Tooltip("Angle of attack is shown while the dynamic pressure is above this, Pa.")]
        [SerializeField] double _angleOfAttackMinimumDynamicPressure = 1000.0;
        [Tooltip("Max-Q has passed once the dynamic pressure has fallen this fraction below the flight's peak.")]
        [SerializeField] double _maxQPassedDrop = 0.05;
        [Tooltip("A dynamic-pressure peak below this is not announced as max-Q, Pa.")]
        [SerializeField] double _maxQMinimumPeak = 5000.0;
        [Tooltip("The aerodynamic-load caution: q·α above this, kPa·deg.")]
        [SerializeField] double _qAlphaCaution = 120.0;
        [Tooltip("The aerodynamic-load caution clears below this fraction of its threshold.")]
        [SerializeField] double _qAlphaClearFraction = 0.9;

        [Header("Structure (spec §2.7, M2)")]
        [Tooltip("Load (fraction of a connection's failure load) from which the load bar and alert are in warning. Caution is "
            + "not tuned here: it starts at the connection's design limit (Core's StructuralLimitRules.UltimateFactor).")]
        [SerializeField] double _loadWarning = 0.9;

        [Header("Flight computer and landing (planning UX §4.2, §6.1, §7.2)")]
        [Tooltip("Seconds the PROGRAM block and the burn's residual stay after a program finishes, refuses or is taken over.")]
        [SerializeField] float _programLingerSeconds = 5f;
        [Tooltip("On an airless body radar altitude becomes the primary altitude below this, m (UX §7.2, radar_primary_alt_m).")]
        [SerializeField] double _radarPrimaryAltitude = 3000.0;
        [Tooltip("The cross-pointer and the descent-rate caution show below this radar altitude, m.")]
        [SerializeField] double _crossPointerBelow = 500.0;
        [Tooltip("The cross-pointer's full scale, m/s (square-root scale).")]
        [SerializeField] double _crossPointerFullScale = 10.0;
        [Tooltip("The STOP gauge (STOP / RDR) turns caution from this fraction …")]
        [SerializeField] double _stopCaution = 0.7;
        [Tooltip("… and warning from this one.")]
        [SerializeField] double _stopWarning = 1.0;
        [Tooltip("Below the cross-pointer height, VS is in caution when descending faster than RDR over this many seconds.")]
        [SerializeField] double _descentRateSeconds = 10.0;
        [Tooltip("A site's slope reads caution above this, degrees (warning from the contact model's slope limit).")]
        [SerializeField] double _slopeCautionDegrees = 8.0;

        [Tooltip("Below this radar altitude on an airless body, stowed legs are a caution, m (UX §7.1).")]
        [SerializeField] double _legsStowedBelow = 1000.0;

        [Tooltip("Read-outs that cost a terrain sample or a list of refusals (the site's, the PROG list's) refresh this often, s.")]
        [SerializeField] float _slowReadoutSeconds = 0.25f;

        [Header("Entry and recovery (UX return-and-entry §8–§10)")]
        [Tooltip("The entry column shows from this long before the entry interface, s (EI − 30 min: the prep window, §8.1).")]
        [SerializeField] double _entryPrepSeconds = 1800.0;
        [Tooltip("Under a canopy and below this altitude in the air the ORBIT block collapses to its header (gate S8: 20 km), m.")]
        [SerializeField] double _orbitCollapseAltitude = 20000.0;
        [Tooltip("Capture: the sensed acceleration from which the γ gauge gives way to the bank indicator, g (§9.3: 0.05 g).")]
        [SerializeField] double _entryCaptureG = 0.05;
        [Tooltip("G, HEAT and BOND turn caution at this fraction of their limit (§9.2: 80 %).")]
        [SerializeField] double _entryCautionFraction = 0.8;
        [Tooltip("BOND turns warning at this fraction of its limit (§9.2: 95 %).")]
        [SerializeField] double _bondWarningFraction = 0.95;
        [Tooltip("SHIELD turns caution below this fraction of its ablator left (§9.2: 25 %).")]
        [SerializeField] double _shieldCautionFraction = 0.25;
        [Tooltip("The stage-attached warning shows inside this time to the interface, s (§8.2: 10 min).")]
        [SerializeField] double _stageAttachedWarningSeconds = 600.0;
        [Tooltip("The heat-shield attitude warning: above this dynamic pressure, Pa (§8.2: 100 Pa) …")]
        [SerializeField] double _shieldAttitudeDynamicPressure = 100.0;
        [Tooltip("… with the shield further than this off the airflow, deg.")]
        [SerializeField] double _shieldAttitudeDegrees = 45.0;

        [Tooltip("The lunar ascent window reads flat (one line, any time) while its TEI Δv spreads less than this over 48 h, m/s (UX §5.2: 20).")]
        [SerializeField] double _liftOffFlatSpread = 20.0;

        [Tooltip("A skip-out is worded once the path shows the next entry, or this far above the interface without one, m.")]
        [SerializeField] double _skipWordingMargin = 50_000.0;
        [Tooltip("A hint stays on its line this long at most, real seconds (UX §14; UX gate B2: 20 s, or until its phase ends or the vehicle is lost).")]
        [SerializeField] float _hintSeconds = 20f;
        [Tooltip("The return-coast hint waits until the interface is at least this far ahead, s (UX §14: a day out).")]
        [SerializeField] double _returnCoastHintAhead = 6 * 3600.0;
        [Tooltip("No hint starts above this warp, and above it simulation time spends a hint's lifetime (lifetime x this in sim seconds): a warp or jump across a hint's moment ends it (S6 T6, UX gate B2).")]
        [SerializeField] float _hintWarpLimit = 4f;


        [Tooltip("A CHUTES row gives the time until a set is safe to deploy only inside this, s; before it, the row names the condition (S5 T8: "
            + "the time extrapolates the descent rate and means nothing high in the entry).")]
        [SerializeField] double _chuteTimeShownSeconds = 120.0;

        [Header("Airless ascent (UX return-and-entry §6.1)")]
        [Tooltip("CLR looks this far ahead along the path, s (§6.1: 60 s) …")]
        [SerializeField] double _clearanceHorizonSeconds = 60.0;
        [Tooltip("… sampling it this often, s.")]
        [SerializeField] double _clearanceStepSeconds = 2.0;
        [Tooltip("CLR reads caution below this least clearance, m (§6.1: 500) …")]
        [SerializeField] double _clearanceCaution = 500.0;
        [Tooltip("… and warning below this, m (§6.1: 150).")]
        [SerializeField] double _clearanceWarning = 150.0;

        public double ClearanceHorizonSeconds => _clearanceHorizonSeconds;
        public double ClearanceStepSeconds => _clearanceStepSeconds;
        public double ClearanceCaution => _clearanceCaution;
        public double ClearanceWarning => _clearanceWarning;
        public double ChuteTimeShownSeconds => _chuteTimeShownSeconds;
        public double SkipWordingMargin => _skipWordingMargin;
        public float HintSeconds => _hintSeconds;
        public double ReturnCoastHintAhead => _returnCoastHintAhead;
        public float HintWarpLimit => _hintWarpLimit;

        public double LiftOffFlatSpread => _liftOffFlatSpread;
        public double EntryPrepSeconds => _entryPrepSeconds;
        public double OrbitCollapseAltitude => _orbitCollapseAltitude;
        public double EntryCaptureG => _entryCaptureG;
        public double EntryCautionFraction => _entryCautionFraction;
        public double BondWarningFraction => _bondWarningFraction;
        public double ShieldCautionFraction => _shieldCautionFraction;
        public double StageAttachedWarningSeconds => _stageAttachedWarningSeconds;
        public double ShieldAttitudeDynamicPressure => _shieldAttitudeDynamicPressure;
        public double ShieldAttitudeAngle => _shieldAttitudeDegrees * System.Math.PI / 180.0;

        public float SlowReadoutSeconds => _slowReadoutSeconds;
        public double LegsStowedBelow => _legsStowedBelow;
        public float ProgramLingerSeconds => _programLingerSeconds;
        public double RadarPrimaryAltitude => _radarPrimaryAltitude;
        public double CrossPointerBelow => _crossPointerBelow;
        public double CrossPointerFullScale => _crossPointerFullScale;
        public double StopCaution => _stopCaution;
        public double StopWarning => _stopWarning;
        public double DescentRateSeconds => _descentRateSeconds;
        public double SlopeCaution => _slopeCautionDegrees * System.Math.PI / 180.0;

        public double FrameHysteresis => _frameHysteresis;
        public float QuietAfterSeconds => _quietAfterSeconds;
        public float AdvisorySeconds => _advisorySeconds;
        public float CautionSeconds => _cautionSeconds;
        public float EventWarningSeconds => _eventWarningSeconds;
        public double TerrainReadoutCeiling => _terrainReadoutCeiling;
        public double MinimumMach => _minimumMach;
        public double AngleOfAttackMinimumDynamicPressure => _angleOfAttackMinimumDynamicPressure;
        public double MaxQPassedDrop => _maxQPassedDrop;
        public double MaxQMinimumPeak => _maxQMinimumPeak;
        public double QAlphaCaution => _qAlphaCaution;
        public double QAlphaClearFraction => _qAlphaClearFraction;
        public double LoadWarning => _loadWarning;

        // The living vehicle on screen (S6 T6; UX living-vehicle §2.4, §5.1, §5.5, §7).
        [Tooltip("A shadow / signal change pins its SYSTEMS row this long, s, at warp up to the pin ceiling (§2.4).")]
        [SerializeField] float _systemsPinSeconds = 10f;
        [Tooltip("Shadow, LOS and AOS pin rows and post the first LOS/AOS only at or below this warp (§2.4, §5.5).")]
        [SerializeField] double _systemsPinMaxWarp = 100.0;
        [Tooltip("At or above this warp the PWR row reads the per-orbit minimum instead of the strobing rate (§2.3).")]
        [SerializeField] double _systemsOrbitMinimumWarp = 1000.0;
        [Tooltip("The warp stop's reason stays under the ladder this long, s (§7).")]
        [SerializeField] float _warpStopReasonSeconds = 5f;
        [Tooltip("A plan node igniting within this, s, whose burn peaks above the wings' g limit makes stowed wings expected (UX gate S6 B2).")]
        [SerializeField] double _stowedBurnLookAhead = 1800.0;
        [Tooltip("Consequences later than a phase's end plus this are not cautions or stop clauses during the phase, s (UX gate S6 B2, SF4).")]
        [SerializeField] double _phaseEndGrace = 3600.0;
        [Tooltip("From this long before the entry interface, a consequence after splashdown plus the recovery wait is neutral, s (UX gate S6 B3).")]
        [SerializeField] double _entryRelevanceLead = 1800.0;

        public float SystemsPinSeconds => _systemsPinSeconds;
        public double SystemsPinMaxWarp => _systemsPinMaxWarp;
        public double SystemsOrbitMinimumWarp => _systemsOrbitMinimumWarp;
        public float WarpStopReasonSeconds => _warpStopReasonSeconds;
        public double StowedBurnLookAhead => _stowedBurnLookAhead;
        public double PhaseEndGrace => _phaseEndGrace;
        public double EntryRelevanceLead => _entryRelevanceLead;
    }
}

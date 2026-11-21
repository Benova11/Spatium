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
    }
}

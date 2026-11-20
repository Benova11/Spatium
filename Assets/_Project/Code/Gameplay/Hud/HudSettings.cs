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
        [Tooltip("Load (fraction of a connection's limit) from which the load bar and alert are in caution.")]
        [SerializeField] double _loadCaution = 0.7;
        [Tooltip("Load (fraction of a connection's limit) from which the load bar and alert are in warning.")]
        [SerializeField] double _loadWarning = 0.9;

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
        public double LoadCaution => _loadCaution;
        public double LoadWarning => _loadWarning;
    }
}

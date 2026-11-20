using UnityEngine;

namespace Spatium.Gameplay.Hud
{
    /// <summary>Tunables of the flight HUD's behaviour (UX spec §2.2, §2.4, §2.5). Fade durations are style and live in the USS.</summary>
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
        [Tooltip("Terrain altitude is shown below this altitude above the datum (m).")]
        [SerializeField] double _terrainReadoutCeiling = 10000.0;

        public double FrameHysteresis => _frameHysteresis;
        public float QuietAfterSeconds => _quietAfterSeconds;
        public float AdvisorySeconds => _advisorySeconds;
        public float CautionSeconds => _cautionSeconds;
        public double TerrainReadoutCeiling => _terrainReadoutCeiling;
    }
}

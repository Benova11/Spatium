using System.Collections.Generic;
using UnityEngine;

namespace Spatium.Gameplay.Bodies
{
    /// <summary>The set of bodies a sandbox session simulates, the launch site, and when the session starts.</summary>
    [CreateAssetMenu(menuName = "Spatium/Universe/Universe", fileName = "Universe")]
    public sealed class UniverseAsset : ScriptableObject
    {
        [SerializeField] List<CelestialBodyAsset> _bodies = new List<CelestialBodyAsset>();

        [Header("Launch site")]
        [SerializeField] CelestialBodyAsset _launchBody;
        [SerializeField] double _launchLatitudeDegrees;
        [SerializeField] double _launchLongitudeDegrees;
        [Tooltip("Height of the pad's vehicle plane above the body's reference radius, metres.")]
        [SerializeField] double _launchAltitude;

        [Header("Session start")]
        [Tooltip("Seconds since J2000 (2000-01-01 12:00 TT).")]
        [SerializeField] double _startTime;

        public IReadOnlyList<CelestialBodyAsset> Bodies => _bodies;
        public CelestialBodyAsset LaunchBody => _launchBody;
        public double LaunchLatitudeDegrees => _launchLatitudeDegrees;
        public double LaunchLongitudeDegrees => _launchLongitudeDegrees;
        public double LaunchAltitude => _launchAltitude;
        public double StartTime => _startTime;
    }
}

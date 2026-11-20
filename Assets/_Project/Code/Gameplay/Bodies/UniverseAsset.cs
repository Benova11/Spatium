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
        [Tooltip("Where the coast drawn around the site runs, metres east of the site (the planet map cannot draw a shoreline).")]
        [SerializeField] double _coastOffsetEast = 950.0;
        [Tooltip("How far from the site the drawn coast reaches before the planet map's own coastline takes over, metres.")]
        [SerializeField] double _coastRange = 60000.0;

        [Header("Session start")]
        [Tooltip("Terrestrial Time seconds since J2000 (2000-01-01 12:00 TT): a UTC date's seconds plus TT − UTC (TimeScales).")]
        [SerializeField] double _startTime;

        public IReadOnlyList<CelestialBodyAsset> Bodies => _bodies;
        public CelestialBodyAsset LaunchBody => _launchBody;
        public double LaunchLatitudeDegrees => _launchLatitudeDegrees;
        public double LaunchLongitudeDegrees => _launchLongitudeDegrees;
        public double LaunchAltitude => _launchAltitude;
        public double CoastOffsetEast => _coastOffsetEast;
        public double CoastRange => _coastRange;
        public double StartTime => _startTime;
    }
}

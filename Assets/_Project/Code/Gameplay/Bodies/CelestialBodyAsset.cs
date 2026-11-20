using Spatium.Services.Rendering;
using UnityEngine;

namespace Spatium.Gameplay.Bodies
{
    /// <summary>
    /// One celestial body: the home of its physical constants (rules §9). SI units; angles are authored in
    /// degrees and converted once by <see cref="BodyDefinitionMapper"/>. Inertial axes are the J2000 ecliptic.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Universe/Celestial Body", fileName = "Body")]
    public sealed class CelestialBodyAsset : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] string _id = "body";
        [SerializeField] string _displayName = "Body";
        [SerializeField] CelestialBodyAsset _parent;

        [Header("Physical (SI)")]
        [SerializeField] double _gravitationalParameter;
        [SerializeField] double _radius;
        [SerializeField] double _atmosphereHeight;

        [Header("Rotation")]
        [SerializeField] double _siderealRotationPeriod;
        [SerializeField] double _rotationAngleAtEpochDegrees;
        [Tooltip("Spin axis (north pole) as a unit vector in the J2000 ecliptic axes.")]
        [SerializeField] double _poleX;
        [SerializeField] double _poleY;
        [SerializeField] double _poleZ = 1.0;

        [Header("Orbit about the parent (mean elements at their epoch)")]
        [Tooltip("Epoch of the elements (and of the mean anomaly), s after J2000. 0 = J2000.")]
        [SerializeField] double _elementsEpoch;
        [SerializeField] double _semiMajorAxis;
        [SerializeField] double _eccentricity;
        [SerializeField] double _inclinationDegrees;
        [SerializeField] double _longitudeOfAscendingNodeDegrees;
        [SerializeField] double _argumentOfPeriapsisDegrees;
        [SerializeField] double _meanAnomalyAtEpochDegrees;

        [Header("Presentation")]
        [SerializeField] SkyPlanetProfile _skyProfile;
        [SerializeField] Color _mapColour = Color.white;
        [Tooltip("Equirectangular surface map shown on the map view's globe.")]
        [SerializeField] Texture2D _mapTexture;
        [Tooltip("Below this altitude the HUD defaults to the surface frame (UX spec §2.2).")]
        [SerializeField] double _surfaceFrameCeiling = 100000.0;
        [SerializeField] string _altitudeDatumLabel = "DATUM";

        public string Id => _id;
        public string DisplayName => _displayName;
        public CelestialBodyAsset Parent => _parent;
        public double GravitationalParameter => _gravitationalParameter;
        public double Radius => _radius;
        public double AtmosphereHeight => _atmosphereHeight;
        public double SiderealRotationPeriod => _siderealRotationPeriod;
        public double RotationAngleAtEpochDegrees => _rotationAngleAtEpochDegrees;
        public double PoleX => _poleX;
        public double PoleY => _poleY;
        public double PoleZ => _poleZ;
        public double SemiMajorAxis => _semiMajorAxis;
        public double Eccentricity => _eccentricity;
        public double InclinationDegrees => _inclinationDegrees;
        public double LongitudeOfAscendingNodeDegrees => _longitudeOfAscendingNodeDegrees;
        public double ArgumentOfPeriapsisDegrees => _argumentOfPeriapsisDegrees;
        public double MeanAnomalyAtEpochDegrees => _meanAnomalyAtEpochDegrees;
        public double ElementsEpoch => _elementsEpoch;
        public SkyPlanetProfile SkyProfile => _skyProfile;
        public Color MapColour => _mapColour;
        public Texture2D MapTexture => _mapTexture;
        public double SurfaceFrameCeiling => _surfaceFrameCeiling;
        public string AltitudeDatumLabel => _altitudeDatumLabel;
    }
}

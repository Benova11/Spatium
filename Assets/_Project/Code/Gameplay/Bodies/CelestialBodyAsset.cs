using System;
using System.Collections.Generic;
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
        [Tooltip("Top of the atmosphere above the radius, m; 0 = airless. Vacuum above it.")]
        [SerializeField] double _atmosphereHeight;

        [Tooltip("The air below the atmosphere height (a layered standard atmosphere + exponential tail). Ignored when airless.")]
        [SerializeField] AtmosphereProfile _atmosphere = new AtmosphereProfile();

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

        [Header("Terrain")]
        [Tooltip("Addresses of the body's height grids (SHG1 bytes, tools/art/fetch-lola.sh): the global grid first, then finer " +
            "regional tiles blended over it. None: the body keeps its analytic ground.")]
        [SerializeField] string[] _heightGridAddresses = Array.Empty<string>();
        [Tooltip("Width of a regional tile's blend into the grid below it, in the tile's cells.")]
        [SerializeField] double _heightGridBlendCells = 32.0;
        [Tooltip("The lowest ground of the height data relative to the reference radius, m (negative below it; LOLA: −9,130 m). " +
            "A bound for the terrain's culling and the sky's sphere under it.")]
        [SerializeField] double _lowestGround;
        [Tooltip("Address of the body's land/sea mask (SLM1 bytes, tools/art/fetch-landsea.sh). None: all land.")]
        [SerializeField] string _landSeaMaskAddress = "";

        [Header("Ground stations (M6 comms)")]
        [Tooltip("Tracking stations on this body: latitude and longitude, degrees; altitude, m; dish diameter, m, and efficiency; elevation mask, degrees.")]
        [SerializeField] List<GroundStationData> _groundStations = new List<GroundStationData>();

        public string Id => _id;
        public string DisplayName => _displayName;
        public CelestialBodyAsset Parent => _parent;
        public double GravitationalParameter => _gravitationalParameter;
        public double Radius => _radius;
        public double AtmosphereHeight => _atmosphereHeight;
        public AtmosphereProfile Atmosphere => _atmosphere;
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

        /// <summary>The height grids' addresses, global first (empty: no DEM).</summary>
        public IReadOnlyList<string> HeightGridAddresses => _heightGridAddresses ?? Array.Empty<string>();

        /// <summary>A regional tile's blend width, cells.</summary>
        public double HeightGridBlendCells => _heightGridBlendCells;

        /// <summary>The lowest ground of the height data relative to the reference radius, m.</summary>
        public double LowestGround => _lowestGround;

        /// <summary>The land/sea mask's address (empty: none, the body is all land).</summary>
        public string LandSeaMaskAddress => _landSeaMaskAddress ?? "";

        /// <summary>The body's ground stations (M6 brief §3; the Earth's three DSN-like sites).</summary>
        public IReadOnlyList<GroundStationData> GroundStations => _groundStations;

#if UNITY_EDITOR
        /// <summary>Editor authoring entry point for the content builders; not available in a player.</summary>
        public void EditorAuthorAtmosphere(AtmosphereProfile atmosphere) => _atmosphere = atmosphere ?? new AtmosphereProfile();

        /// <summary>Editor authoring entry point: the body's height grids, global first.</summary>
        public void EditorAuthorHeightGrids(string[] addresses) => _heightGridAddresses = addresses ?? Array.Empty<string>();

        /// <summary>Editor authoring entry point: the body's land/sea mask address (empty for none).</summary>
        public void EditorAuthorLandSeaMask(string address) => _landSeaMaskAddress = address ?? "";
#endif

        /// <summary>
        /// The serialized air of a body (SI; mapped to Core's <c>AtmosphereDefinition</c> by <see cref="BodyDefinitionMapper"/>):
        /// gas constants, the layer table (base geopotential altitude m′, base temperature K, lapse rate K/m′) up to the
        /// geometric <see cref="LayeredTop"/>, then the tail nodes (geometric altitude m, T K, p Pa, ρ kg/m³).
        /// </summary>
        [Serializable]
        public sealed class AtmosphereProfile
        {
            [SerializeField] double _seaLevelPressure;
            [SerializeField] double _gasConstant;
            [SerializeField] double _heatCapacityRatio;
            [SerializeField] double _referenceGravity;
            [SerializeField] double _geopotentialRadius;
            [SerializeField] double _layeredTop;
            [SerializeField] List<Layer> _layers = new List<Layer>();
            [SerializeField] List<TailNode> _tail = new List<TailNode>();

            [Tooltip("Entry interface above the reference radius, m (Apollo 121.9 km; brief §F). 0: no entry corridor.")]
            [SerializeField] double _entryInterfaceAltitude = 121_900.0;
            [Tooltip("Entry corridor at the interface, deg (Graves & Harpold, NASA TN D-6725: −7.4 steep … −5.2 shallow at 10.98 km/s, L/D 0.3; (U) ±0.2).")]
            [SerializeField] double _corridorSteepDegrees = -7.4;
            [SerializeField] double _corridorShallowDegrees = -5.2;
            [Tooltip("The angle to aim for inside the corridor, deg (Apollo −6.5; UX return-and-entry §7.2: the gauge's target tick).")]
            [SerializeField] double _corridorTargetDegrees = -6.5;
            [Tooltip("The entry program's default downrange from the interface to landing, m, and the footprint from full lift-down to full " +
                     "lift-up (M5 brief §B/§D: 2,500 km, 1,400–3,500 km); 0: no landing point is predicted.")]
            [SerializeField] double _entryNominalRange = 2_500_000.0;
            [SerializeField] double _entryShortRange = 1_400_000.0;
            [SerializeField] double _entryLongRange = 3_500_000.0;
            [Tooltip("Time from the interface to landing at the nominal range, s (EI → 8 km 465 s, then ≈ 6 min under the chutes; (U)).")]
            [SerializeField] double _entryDuration = 850.0;
            [Tooltip("The Sutton–Graves stagnation-heating constant of this air, kg^½/m (Earth air 1.7415e-4, NASA TR R-376); 0: no heating.")]
            [SerializeField] double _stagnationHeatingConstant = Spatium.Core.Thermal.SuttonGraves.EarthAir;

            public AtmosphereProfile()
            {
            }

            public AtmosphereProfile(double seaLevelPressure, double gasConstant, double heatCapacityRatio, double referenceGravity,
                double geopotentialRadius, double layeredTop, List<Layer> layers, List<TailNode> tail)
            {
                _seaLevelPressure = seaLevelPressure;
                _gasConstant = gasConstant;
                _heatCapacityRatio = heatCapacityRatio;
                _referenceGravity = referenceGravity;
                _geopotentialRadius = geopotentialRadius;
                _layeredTop = layeredTop;
                _layers = layers ?? new List<Layer>();
                _tail = tail ?? new List<TailNode>();
            }

            public double SeaLevelPressure => _seaLevelPressure;
            public double GasConstant => _gasConstant;
            public double HeatCapacityRatio => _heatCapacityRatio;
            public double ReferenceGravity => _referenceGravity;
            public double GeopotentialRadius => _geopotentialRadius;
            public double LayeredTop => _layeredTop;
            public IReadOnlyList<Layer> Layers => _layers;
            public IReadOnlyList<TailNode> Tail => _tail;
            public double EntryInterfaceAltitude => _entryInterfaceAltitude;
            public double CorridorSteepDegrees => _corridorSteepDegrees;
            public double CorridorShallowDegrees => _corridorShallowDegrees;
            public double CorridorTargetDegrees => _corridorTargetDegrees;
            public double EntryNominalRange => _entryNominalRange;
            public double EntryShortRange => _entryShortRange;
            public double EntryLongRange => _entryLongRange;
            public double EntryDuration => _entryDuration;
            public double StagnationHeatingConstant => _stagnationHeatingConstant;
        }

        /// <summary>One layer: base geopotential altitude (m′), base temperature (K), lapse rate (K/m′).</summary>
        [Serializable]
        public sealed class Layer
        {
            [SerializeField] double _baseGeopotentialAltitude;
            [SerializeField] double _baseTemperature;
            [SerializeField] double _lapseRate;

            Layer()
            {
            }

            public Layer(double baseGeopotentialAltitude, double baseTemperature, double lapseRate)
            {
                _baseGeopotentialAltitude = baseGeopotentialAltitude;
                _baseTemperature = baseTemperature;
                _lapseRate = lapseRate;
            }

            public double BaseGeopotentialAltitude => _baseGeopotentialAltitude;
            public double BaseTemperature => _baseTemperature;
            public double LapseRate => _lapseRate;
        }

        /// <summary>One tail node: geometric altitude (m), temperature (K), pressure (Pa), density (kg/m³).</summary>
        [Serializable]
        public sealed class TailNode
        {
            [SerializeField] double _altitude;
            [SerializeField] double _temperature;
            [SerializeField] double _pressure;
            [SerializeField] double _density;

            TailNode()
            {
            }

            public TailNode(double altitude, double temperature, double pressure, double density)
            {
                _altitude = altitude;
                _temperature = temperature;
                _pressure = pressure;
                _density = density;
            }

            public double Altitude => _altitude;
            public double Temperature => _temperature;
            public double Pressure => _pressure;
            public double Density => _density;
        }

        /// <summary>One ground station as authored.</summary>
        [Serializable]
        public sealed class GroundStationData
        {
            public string name;
            public double latitudeDegrees;
            public double longitudeDegrees;
            public double altitude;
            public double apertureDiameter = 34;
            public double apertureEfficiency = 0.6;
            public double elevationMaskDegrees = 10;
        }
    }
}

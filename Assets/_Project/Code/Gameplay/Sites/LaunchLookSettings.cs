using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// The launch's look as data (Sprint 6 T2; rules §9, one home per number): the pad's floodlights and the camera's night exposure by
    /// them, the plume's light on its surroundings and the camera stopping down for it, the deluge's steam cloud and the water it leaves.
    /// Written by the content builder (<c>LaunchSiteContentBuilder</c>); presentation only — nothing here touches the simulation.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Sites/Launch Look Settings", fileName = "LaunchLookSettings")]
    public sealed class LaunchLookSettings : ScriptableObject
    {
        [Header("Floodlights")]
        [Tooltip("The Sun's elevation at the site where the floodlights begin to come on, degrees.")]
        [SerializeField] double _floodlightsOnElevation = 3.0;
        [Tooltip("The Sun's elevation at the site by which they are full on, degrees.")]
        [SerializeField] double _floodlightsFullElevation = -4.0;
        [Tooltip("The floodlights' illuminance on the vehicle at the pad, lux (the smoke's share of their light).")]
        [SerializeField] float _floodlightIlluminance = 90f;

        [Header("Night exposure at the pad (EV100)")]
        [Tooltip("The camera's exposure on the floodlit pad at night: the lit vehicle reads, the stars mostly do not.")]
        [SerializeField] double _floodlitExposure = 3.0;
        [Tooltip("How far from the site the floodlit exposure holds, m.")]
        [SerializeField] double _floodlitRange = 6000.0;
        [Tooltip("How far above the floodlit exposure the band reaches with the lights full on, stops (the meter's headroom).")]
        [SerializeField] double _floodlitHeadroom = 0.5;
        [Tooltip("Through dusk, as the lights come up: how far the band's floor sits below the floodlit exposure with them off, stops.")]
        [SerializeField] double _floodlitDuskFloor = 6.0;
        [Tooltip("Through dusk: how far the band's ceiling sits above it with the lights off, stops.")]
        [SerializeField] double _floodlitDuskCeiling = 10.0;

        [Header("Plume light")]
        [Tooltip("A sea-level engine's plume as a point source at full thrust in thick air, candela.")]
        [SerializeField] float _plumeCandelaPerEngine = 3.5e6f;
        [Tooltip("A vacuum engine's (or any plume in thin air) share of that.")]
        [SerializeField] float _vacuumPlumeShare = 0.04f;
        [Tooltip("Where the light sits below the nozzles along the thrust, m (the brightest stretch of the plumes).")]
        [SerializeField] float _plumeLightOffset = 9f;
        [Tooltip("The plume light's colour (sRGB, as a light's).")]
        [SerializeField] Color _plumeLightColour = new Color(1f, 0.78f, 0.55f);
        [Tooltip("The core luminance of a sea-level plume side on, nits (the plume material's own): the camera's stop-down is metered on it.")]
        [SerializeField] double _plumeCoreLuminance = 2.2e5;
        [Tooltip("Where the metered plume core lands, times the tonemapper's white: well clipped, so the lit vehicle beside it still reads.")]
        [SerializeField] double _plumeExposureTarget = 1500.0;
        [Tooltip("A plume farther than this from the focus has no say in the exposure, m.")]
        [SerializeField] double _plumeExposureRange = 4000.0;

        [Header("Deluge and ground cloud")]
        [Tooltip("Addressable address of the deluge cloud prefab (a LaunchCloudView at its root), placed at the pad.")]
        [SerializeField] string _cloudAddress;
        [Tooltip("The trench cloud is fed while the nozzles are below this height above the pad, m.")]
        [SerializeField] float _cloudOnsetHeight = 220f;
        [Tooltip("How sharply the trench's feed falls off as the nozzles climb toward the onset height (exponent).")]
        [SerializeField] float _cloudOnsetFalloff = 1.5f;
        [Tooltip("After the engines have climbed away the trench and the mount go on steaming, fading over this time constant, s.")]
        [SerializeField] float _cloudLinger = 5f;
        [Tooltip("The mount's boil is fed while the nozzles are below this height, m.")]
        [SerializeField] float _mountBoilHeight = 60f;
        [Tooltip("A firing vehicle farther than this from the site's point (horizontally) feeds no cloud, m.")]
        [SerializeField] float _cloudSiteRadius = 400f;
        [Tooltip("The column below a climbing vehicle is fed up to this height, m (the cloud's box; the trail carries on above).")]
        [SerializeField] float _columnTop = 480f;
        [Tooltip("The column starts once the nozzles are this high, m (and never forms lower).")]
        [SerializeField] float _columnStart = 6f;
        [Tooltip("Over how many metres of climb the column's feed eases in at the start and out at the top, m.")]
        [SerializeField] float _columnRamp = 40f;
        [Tooltip("Where the column's billows form below the nozzles, m (the hot plume above them is clear).")]
        [SerializeField] float _columnBelowNozzles = 70f;
        [Tooltip("Wind over the pad (east, north), m/s: the cloud drifts with it.")]
        [SerializeField] Vector2 _wind = new Vector2(-2.2f, 1.4f);
        [Tooltip("The deluge's water on the ground: seconds to soak in, and to dry off afterwards.")]
        [SerializeField] float _wetnessRise = 4f;
        [SerializeField] float _wetnessDecay = 600f;
        [Tooltip("The trench's feed above which the deluge wets the ground (0–1).")]
        [SerializeField] float _wettingFeed = 0.15f;

        [Header("Vegetation (round the camera)")]
        [Tooltip("Plants are scattered within this distance of the camera, m, and only below the ceiling's height over the site (m).")]
        [SerializeField] float _vegetationRadius = 520f;
        [SerializeField] float _vegetationCeiling = 1500f;
        [Tooltip("Tile size, m; full density within the near distance, the mid share of the plants out to the mid distance, the far share beyond (m).")]
        [SerializeField] float _vegetationTile = 40f;
        [SerializeField] float _vegetationNear = 110f;
        [SerializeField] float _vegetationMid = 260f;
        [SerializeField] float _vegetationMidShare = 0.4f;
        [SerializeField] float _vegetationFarShare = 0.15f;
        [Tooltip("The mid and far plants' size over the near ones' (fewer but larger: the same cover from afar).")]
        [SerializeField] Vector2 _vegetationGrowth = new Vector2(1.15f, 1.35f);
        [Tooltip("The share of shrubs that are saw palmettos (the rest scrub bushes).")]
        [SerializeField] float _palmettoShare = 0.55f;
        [Tooltip("Tiles built a frame at most (the nearest missing first).")]
        [SerializeField] int _vegetationBuildsPerFrame = 6;

        [Header("The exhaust column")]
        [Tooltip("The climbing vehicle's exhaust column's own tunables (S6 T10).")]
        [SerializeField] Spatium.Gameplay.Vehicles.ExhaustColumnSettings _exhaustColumn;

#if UNITY_EDITOR
        /// <summary>Editor authoring entry point for the content builder; not available in a player.</summary>
        public void EditorAuthor(string cloudAddress, float plumeCoreLuminance)
        {
            _cloudAddress = cloudAddress;
            _plumeCoreLuminance = plumeCoreLuminance;
        }
#endif

        public double FloodlightsOnElevation => _floodlightsOnElevation;
        public double FloodlightsFullElevation => _floodlightsFullElevation;
        public float FloodlightIlluminance => _floodlightIlluminance;
        public double FloodlitExposure => _floodlitExposure;
        public double FloodlitRange => _floodlitRange;
        public double FloodlitHeadroom => _floodlitHeadroom;
        public double FloodlitDuskFloor => _floodlitDuskFloor;
        public double FloodlitDuskCeiling => _floodlitDuskCeiling;
        public float PlumeCandelaPerEngine => _plumeCandelaPerEngine;
        public float VacuumPlumeShare => _vacuumPlumeShare;
        public float PlumeLightOffset => _plumeLightOffset;
        public Color PlumeLightColour => _plumeLightColour;
        public double PlumeCoreLuminance => _plumeCoreLuminance;
        public double PlumeExposureTarget => _plumeExposureTarget;
        public double PlumeExposureRange => _plumeExposureRange;
        public string CloudAddress => _cloudAddress;
        public float CloudOnsetHeight => _cloudOnsetHeight;
        public float CloudOnsetFalloff => _cloudOnsetFalloff;
        public float CloudLinger => _cloudLinger;
        public float MountBoilHeight => _mountBoilHeight;
        public float CloudSiteRadius => _cloudSiteRadius;
        public float ColumnTop => _columnTop;
        public float ColumnBelowNozzles => _columnBelowNozzles;
        public float ColumnStart => _columnStart;
        public float ColumnRamp => _columnRamp;
        public Vector2 Wind => _wind;
        public float WetnessRise => _wetnessRise;
        public float WetnessDecay => _wetnessDecay;
        public float WettingFeed => _wettingFeed;
        public float VegetationRadius => _vegetationRadius;
        public float VegetationCeiling => _vegetationCeiling;
        public float VegetationTile => _vegetationTile;
        public float VegetationNear => _vegetationNear;
        public float VegetationMid => _vegetationMid;
        public float VegetationMidShare => _vegetationMidShare;
        public float VegetationFarShare => _vegetationFarShare;
        public Vector2 VegetationGrowth => _vegetationGrowth;
        public float PalmettoShare => _palmettoShare;
        public int VegetationBuildsPerFrame => _vegetationBuildsPerFrame;
        public Spatium.Gameplay.Vehicles.ExhaustColumnSettings ExhaustColumn => _exhaustColumn;
    }
}

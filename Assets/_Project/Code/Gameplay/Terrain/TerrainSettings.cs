using UnityEngine;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// Tunables of the near-surface terrain (one home per number, rules §9; ADR-0021's local terrain patches): when the patches
    /// take over from the sky's sphere, how the quadtree refines, the patch mesh's shape and the build budget. How finely the
    /// quadtree splits is the graphics quality tier's (<c>GraphicsQualityTier.TerrainSplitDistance</c>). SI units.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Terrain", fileName = "TerrainSettings")]
    public sealed class TerrainSettings : ScriptableObject
    {
        [Header("Hand-over from the sky's sphere")]
        [Tooltip("Below this altitude above the datum the terrain patches draw the body (it must have a height field), m.")]
        [SerializeField] double _activationAltitude = 400000.0;
        [Tooltip("While the patches draw the body, the sky's own sphere is drawn this far below the body's lowest ground, m.")]
        [SerializeField] double _skyGroundMargin = 1000.0;

        [Header("Quadtree")]
        [Tooltip("Deepest level of the cube-sphere quadtree (level 0 = a whole cube face). Level 14 is a 167 m patch, 5.2 m " +
                 "cells: finer than the height data (118 m, bicubic) need — the shader draws what is smaller.")]
        [SerializeField] int _maxLevel = 14;
        [Tooltip("Patches wholly outside this cone about the view direction (half-angle, degrees) are drawn but not refined.")]
        [SerializeField] double _refineConeDegrees = 60.0;
        [Tooltip("Patches nearer than this to the camera are refined whatever the view direction (shadows, a turning camera), m.")]
        [SerializeField] double _refineAllWithin = 300.0;

        [Header("Patch mesh")]
        [Tooltip("Cells along each side of a patch.")]
        [SerializeField] int _resolution = 32;
        [Tooltip("Skirt depth per metre of cell size (the sphere's sagitta over a cell is added).")]
        [SerializeField] double _skirtPerCell = 0.3;
        [Tooltip("Period of the surface shader's procedural detail, m (a power of two, four times the largest crater cell at least).")]
        [SerializeField] double _detailPeriod = 32768.0;

        [Header("Terrain self-shadow (horizon toward the Sun)")]
        [Tooltip("How far along the Sun's azimuth each vertex looks for the terrain that hides the Sun, m (a 3 km rim at a 3° Sun " +
                 "throws its shadow ~57 km).")]
        [SerializeField] double _horizonReach = 60000.0;
        [Tooltip("Each step of the horizon march is this much longer than the last (the first is half a cell or half the data's spacing).")]
        [SerializeField] double _horizonStepGrowth = 1.2;
        [Tooltip("A drawn patch is rebuilt once the Sun's direction over the body has turned this far since it was built, degrees " +
                 "(its elevation is followed live; only its azimuth is baked).")]
        [SerializeField] double _horizonRefreshDegrees = 2.0;
        [Tooltip("The horizon march may stop once no farther ground can rise above the Sun's elevation less this, degrees: the refresh " +
                 "angle and a little more (the Sun sinks at most that far before the patch is rebuilt).")]
        [SerializeField] double _horizonMarginDegrees = 2.5;
        [Tooltip("Only terrain patches within this distance of the camera cast into the Sun's shadow map (near-field objects: the " +
                 "vehicle on the ground and its shadow); beyond, the ground shades itself from its baked horizon, m.")]
        [SerializeField] double _shadowCasterRange = 3000.0;

        [Header("Rocks (visual only)")]
        [Tooltip("Rocks are scattered within this distance of the camera, m (and only while the camera is this close to the ground).")]
        [SerializeField] double _rockRadius = 70.0;
        [Tooltip("Side of the ground cells that each hold at most one rock, m.")]
        [SerializeField] double _rockCell = 1.5;
        [Tooltip("Rocks larger than 1 m per square metre (k in N(>D) = k·D^−slope; ≈ 8 rocks over 0.3 m within 50 m).")]
        [SerializeField] double _rockDensity = 3e-4;
        [Tooltip("Slope of the cumulative size distribution (many small, few large).")]
        [SerializeField] double _rockSlope = 2.5;
        [Tooltip("Smallest rock drawn, m.")]
        [SerializeField] double _rockMinDiameter = 0.05;
        [Tooltip("Largest rock drawn, m (well below what the contact model would have to know about).")]
        [SerializeField] double _rockMaxDiameter = 1.2;
        [Tooltip("A rock is drawn while its diameter exceeds its distance times this angle, rad.")]
        [SerializeField] double _rockVisibleAngle = 0.003;
        [Tooltip("No rock lies within this distance of the vehicle's ground point when it appears (the pads' reach is 5.5 m), m.")]
        [SerializeField] double _rockExclusion = 7.0;
        [Tooltip("Pebbles up to this size may lie anywhere, under the pads too (a leg's stroke is 0.7 m), m.")]
        [SerializeField] double _rockPebbleSize = 0.15;
        [Tooltip("A rock leans up to this far off the ground's up, either way about two axes, degrees.")]
        [SerializeField] double _rockTiltDegrees = 15.0;
        [Tooltip("A rock's height as a fraction of its diameter: between these.")]
        [SerializeField] double _rockHeightMin = 0.5;
        [Tooltip("(the largest height fraction)")]
        [SerializeField] double _rockHeightMax = 0.85;
        [Tooltip("A rock's depth across as a fraction of its diameter: between these.")]
        [SerializeField] double _rockAspectMin = 0.75;
        [Tooltip("(the largest depth fraction)")]
        [SerializeField] double _rockAspectMax = 1.1;
        [Tooltip("How much of a rock's height is buried in the regolith.")]
        [SerializeField] double _rockSink = 0.35;
        [Tooltip("Most rocks drawn at once.")]
        [SerializeField] int _maxRocks = 2400;
        [Tooltip("The scatter is gathered again once the camera has moved this far, m.")]
        [SerializeField] double _rockRefresh = 1.0;

        [Header("Build budget")]
        [Tooltip("Background threads that build patch meshes.")]
        [SerializeField] int _builderThreads = 6;
        [Tooltip("Patch builds in flight at once.")]
        [SerializeField] int _maxBuildsInFlight = 12;
        [Tooltip("Built patches uploaded to the GPU per frame at most.")]
        [SerializeField] int _maxUploadsPerFrame = 16;
        [Tooltip("Patch views (each with its mesh) made at session start on a body the patches draw: the descent's working set.")]
        [SerializeField] int _warmPatchViews = 800;
        [Tooltip("Built patches kept (drawn or recently drawn) before the least recently used are released.")]
        [SerializeField] int _cacheCapacity = 900;
        [Tooltip("Over capacity, a patch neither drawn nor asked about for this long is released, s.")]
        [SerializeField] double _evictionAge = 1.0;

        [Header("Horizon culling")]
        [Tooltip("The coarse relief map's room for what falls between its 0.25° samples, m (a crater under ~8 km is at most ~1.5 km deep).")]
        [SerializeField] double _reliefMapMargin = 1500.0;
        [Tooltip("The lowest-ground profile round the camera is gathered again once the camera has moved this far over the body, degrees.")]
        [SerializeField] double _floorRefreshDegrees = 0.1;

        public double ActivationAltitude => _activationAltitude;
        public double SkyGroundMargin => _skyGroundMargin;
        public int MaxLevel => _maxLevel;
        public double RefineConeDegrees => _refineConeDegrees;
        public double RefineAllWithin => _refineAllWithin;
        public int BuilderThreads => _builderThreads;
        public int MaxBuildsInFlight => _maxBuildsInFlight;
        public int MaxUploadsPerFrame => _maxUploadsPerFrame;
        public int CacheCapacity => _cacheCapacity;
        public double EvictionAge => _evictionAge;
        public double ReliefMapMargin => _reliefMapMargin;
        public double FloorRefreshDegrees => _floorRefreshDegrees;
        public double RockRadius => _rockRadius;
        public double RockCell => _rockCell;
        public double RockDensity => _rockDensity;
        public double RockSlope => _rockSlope;
        public double RockMinDiameter => _rockMinDiameter;
        public double RockMaxDiameter => _rockMaxDiameter;
        public double RockVisibleAngle => _rockVisibleAngle;
        public double RockExclusion => _rockExclusion;
        public double RockSink => _rockSink;
        public double RockPebbleSize => _rockPebbleSize;
        public double RockTiltDegrees => _rockTiltDegrees;
        public double RockHeightMin => _rockHeightMin;
        public double RockHeightMax => _rockHeightMax;
        public double RockAspectMin => _rockAspectMin;
        public double RockAspectMax => _rockAspectMax;
        public int MaxRocks => _maxRocks;
        public double RockRefresh => _rockRefresh;
        public double HorizonRefreshDegrees => _horizonRefreshDegrees;
        public int WarmPatchViews => _warmPatchViews;
        public double ShadowCasterRange => _shadowCasterRange;

        /// <summary>The patch mesh shape.</summary>
        public TerrainMeshShape Shape => new TerrainMeshShape(_resolution, _skirtPerCell, _detailPeriod, _horizonReach, _horizonStepGrowth,
            _horizonMarginDegrees * System.Math.PI / 180.0);
    }
}

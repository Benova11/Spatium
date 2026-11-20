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
        [Tooltip("Period of the surface shader's procedural detail, m (a power of two).")]
        [SerializeField] double _detailPeriod = 8192.0;

        [Header("Build budget")]
        [Tooltip("Background threads that build patch meshes.")]
        [SerializeField] int _builderThreads = 3;
        [Tooltip("Patch builds in flight at once.")]
        [SerializeField] int _maxBuildsInFlight = 12;
        [Tooltip("Built patches uploaded to the GPU per frame at most.")]
        [SerializeField] int _maxUploadsPerFrame = 16;
        [Tooltip("Built patches kept (drawn or recently drawn) before the least recently used are released.")]
        [SerializeField] int _cacheCapacity = 900;

        public double ActivationAltitude => _activationAltitude;
        public double SkyGroundMargin => _skyGroundMargin;
        public int MaxLevel => _maxLevel;
        public double RefineConeDegrees => _refineConeDegrees;
        public double RefineAllWithin => _refineAllWithin;
        public int BuilderThreads => _builderThreads;
        public int MaxBuildsInFlight => _maxBuildsInFlight;
        public int MaxUploadsPerFrame => _maxUploadsPerFrame;
        public int CacheCapacity => _cacheCapacity;

        /// <summary>The patch mesh shape.</summary>
        public TerrainMeshShape Shape => new TerrainMeshShape(_resolution, _skirtPerCell, _detailPeriod);
    }
}

using UnityEngine;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>Tunables of the external flight camera (one home per number, rules §9).</summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Camera Rig", fileName = "CameraRigSettings")]
    public sealed class CameraRigSettings : ScriptableObject
    {
        [SerializeField] float _defaultDistance = 90f;
        [SerializeField] float _minDistance = 8f;
        [SerializeField] float _maxDistance = 20000f;
        [SerializeField] float _zoomPerNotch = 1.25f;
        [SerializeField] float _fastZoomPerNotch = 2f;
        [SerializeField] float _degreesPerPixel = 0.25f;
        [SerializeField] float _defaultElevationDegrees = 8f;
        [SerializeField] float _defaultAzimuthDegrees = 135f;
        [SerializeField] float _zoomDampingSeconds = 0.12f;
        [SerializeField] float _nearClip = 0.5f;
        [SerializeField] float _farClip = 3000000f;
        [Tooltip("The external views' vertical field of view, degrees (the cockpit's is the cockpit settings').")]
        [SerializeField] float _fieldOfView = 60f;

        [Header("Near the ground on an airless body (planning UX §7.7)")]
        [Tooltip("Below this radar altitude the chase follows the surface velocity's heading and V offers DOWN, m.")]
        [SerializeField] float _groundRelativeBelow = 5000f;
        [Tooltip("Seconds the chase takes to swing to the surface heading (reduce-motion: cut).")]
        [SerializeField] float _groundRelativeEaseSeconds = 1f;
        [Tooltip("The DOWN look stands this far beside the vehicle's axis, m …")]
        [SerializeField] float _downLookSide = 7f;
        [Tooltip("… this far below its focus point, m …")]
        [SerializeField] float _downLookDrop = 2f;
        [Tooltip("… and leans this far from straight down toward the surface heading, degrees.")]
        [SerializeField] float _downLookLeanDegrees = 25f;
        [Tooltip("The camera never goes closer to the terrain than this, m.")]
        [SerializeField] float _terrainClearance = 2f;

        [Header("Chase framing (UX gate N5, ChaseFraming)")]
        [Tooltip("The chase never stands so far that the vehicle's reach from its centre of mass spans fewer pixels than this (at the view's height).")]
        [SerializeField] float _minVehiclePixels = 80f;
        [Tooltip("The limb stays within this share of the half field of view from the frame's centre, 0..1.")]
        [SerializeField] float _limbBand = 0.5f;
        [Tooltip("The limb rule applies while the limb lies at most this far below the horizontal (near the body), degrees.")]
        [SerializeField] float _limbMaxDepressionDegrees = 40f;

        [Header("The splashdown moment (return UX §10.3–§10.4, gate B9)")]
        [Tooltip("The camera eases to the three-quarter view of capsule and canopy over this, s; the summary follows (reduce-motion: cut).")]
        [SerializeField] float _splashEaseSeconds = 4f;
        [Tooltip("The three-quarter view's elevation above the sea, degrees …")]
        [SerializeField] float _splashElevationDegrees = 18f;
        [Tooltip("… its bearing turned this far from where the chase stood, degrees …")]
        [SerializeField] float _splashTurnDegrees = 45f;
        [Tooltip("… and its distance from the capsule, m (capsule and canopy in frame).")]
        [SerializeField] float _splashDistance = 45f;

        public float DefaultDistance => _defaultDistance;
        public float MinDistance => _minDistance;
        public float MaxDistance => _maxDistance;
        public float ZoomPerNotch => _zoomPerNotch;
        public float FastZoomPerNotch => _fastZoomPerNotch;
        public float DegreesPerPixel => _degreesPerPixel;
        public float DefaultElevationDegrees => _defaultElevationDegrees;
        public float DefaultAzimuthDegrees => _defaultAzimuthDegrees;
        public float ZoomDampingSeconds => _zoomDampingSeconds;
        public float NearClip => _nearClip;
        public float FarClip => _farClip;
        public float FieldOfView => _fieldOfView;
        public float GroundRelativeBelow => _groundRelativeBelow;
        public float GroundRelativeEaseSeconds => _groundRelativeEaseSeconds;
        public float DownLookSide => _downLookSide;
        public float DownLookDrop => _downLookDrop;
        public float DownLookLeanDegrees => _downLookLeanDegrees;
        public float TerrainClearance => _terrainClearance;
        public float MinVehiclePixels => _minVehiclePixels;
        public float LimbBand => _limbBand;
        public float LimbMaxDepressionDegrees => _limbMaxDepressionDegrees;
        public float SplashEaseSeconds => _splashEaseSeconds;
        public float SplashElevationDegrees => _splashElevationDegrees;
        public float SplashTurnDegrees => _splashTurnDegrees;
        public float SplashDistance => _splashDistance;
    }
}

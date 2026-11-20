using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>Tunables of the assembly hall camera (one home per number, rules §9).</summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Assembly Camera", fileName = "AssemblyCameraSettings")]
    public sealed class AssemblyCameraSettings : ScriptableObject
    {
        [SerializeField] float _verticalFieldOfView = 40f;
        [SerializeField] float _defaultAzimuthDegrees = 35f;
        [SerializeField] float _defaultElevationDegrees = 8f;
        [SerializeField] float _minDistance = 3f;
        [SerializeField] float _maxDistance = 600f;
        [SerializeField] float _zoomPerNotch = 1.15f;
        [SerializeField] float _fastZoomPerNotch = 1.6f;
        [SerializeField] float _degreesPerPixel = 0.25f;

        [Tooltip("Height moved per pixel of pan drag, as a fraction of the camera distance.")]
        [SerializeField] float _panPerPixel = 0.0015f;

        [Tooltip("Height moved per Shift+wheel notch, as a fraction of the camera distance.")]
        [SerializeField] float _panPerNotch = 0.08f;

        [Tooltip("Height moved per second with PgUp/PgDn held, as a fraction of the camera distance.")]
        [SerializeField] float _heightSpeed = 0.6f;

        [Tooltip("Exponential smoothing of every camera motion, seconds.")]
        [SerializeField] float _dampingSeconds = 0.12f;

        [Tooltip("The camera never goes lower than this above the floor, m.")]
        [SerializeField] float _minHeightAboveFloor = 1.2f;

        [Tooltip("Framing margin: the framed extent is grown by this factor.")]
        [SerializeField] float _framingMargin = 1.12f;

        [Tooltip("Lowest elevation the camera may orbit to, degrees.")]
        [SerializeField] float _minElevationDegrees = -30f;

        [Tooltip("Highest elevation the camera may orbit to, degrees.")]
        [SerializeField] float _maxElevationDegrees = 85f;

        [SerializeField] float _nearClip = 0.1f;
        [SerializeField] float _farClip = 5000f;

        public float VerticalFieldOfView => _verticalFieldOfView;
        public float DefaultAzimuthDegrees => _defaultAzimuthDegrees;
        public float DefaultElevationDegrees => _defaultElevationDegrees;
        public float MinDistance => _minDistance;
        public float MaxDistance => _maxDistance;
        public float ZoomPerNotch => _zoomPerNotch;
        public float FastZoomPerNotch => _fastZoomPerNotch;
        public float DegreesPerPixel => _degreesPerPixel;
        public float PanPerPixel => _panPerPixel;
        public float PanPerNotch => _panPerNotch;
        public float HeightSpeed => _heightSpeed;
        public float DampingSeconds => _dampingSeconds;
        public float MinHeightAboveFloor => _minHeightAboveFloor;
        public float FramingMargin => _framingMargin;
        public float MinElevationDegrees => _minElevationDegrees;
        public float MaxElevationDegrees => _maxElevationDegrees;
        public float NearClip => _nearClip;
        public float FarClip => _farClip;
    }
}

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
    }
}

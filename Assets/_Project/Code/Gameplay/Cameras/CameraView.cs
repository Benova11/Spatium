using UnityEngine;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>The flight camera in the scene. Passive: a pose and clip planes are set on it.</summary>
    public sealed class CameraView : MonoBehaviour
    {
        [SerializeField] Camera _camera;

        public Camera Camera => _camera;

        public void SetPose(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
        }

        public void SetClipPlanes(float near, float far)
        {
            _camera.nearClipPlane = near;
            _camera.farClipPlane = far;
        }

        /// <summary>Vertical field of view, degrees.</summary>
        public void SetFieldOfView(float degrees)
        {
            _camera.fieldOfView = degrees;
        }

        public void SetActive(bool active)
        {
            _camera.enabled = active;
        }

        /// <summary>The camera's pixel size.</summary>
        public Vector2 PixelSize => new Vector2(_camera.pixelWidth, _camera.pixelHeight);

        /// <summary>
        /// Projects a scene point to the camera's pixels (origin bottom-left) and gives its depth (m along the view) and the pixels a
        /// metre spans there; false when it is behind the camera.
        /// </summary>
        public bool TryProject(Vector3 scene, out Vector2 pixels, out float pixelsPerMetre)
        {
            Vector3 point = _camera.WorldToScreenPoint(scene);
            pixels = new Vector2(point.x, point.y);
            pixelsPerMetre = point.z > 0 ? _camera.pixelHeight * 0.5f / (point.z * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad)) : 0f;
            return point.z > 0;
        }
    }
}

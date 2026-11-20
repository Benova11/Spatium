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
    }
}

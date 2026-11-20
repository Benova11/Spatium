using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>The launch facility's root in the scene (local axes: X east, Y up, Z north). Passive.</summary>
    public sealed class LaunchSiteView : MonoBehaviour
    {
        public void SetPose(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible)
            {
                gameObject.SetActive(visible);
            }
        }
    }
}

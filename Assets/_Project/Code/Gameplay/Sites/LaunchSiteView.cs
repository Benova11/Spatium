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

        /// <summary>Parents a facility piece to the site at <paramref name="localPosition"/> (pad-frame axes).</summary>
        public void Attach(Transform piece, Vector3 localPosition)
        {
            piece.SetParent(transform, false);
            piece.localPosition = localPosition;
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

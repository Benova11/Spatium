using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// A disc of open sea laid at sea level under a vehicle on or above the water (UX return-and-entry §10.3 "the capsule afloat"; the
    /// planet's own ocean shading is a later look task). Passive: placed, sized and shown by its presenter.
    /// </summary>
    public sealed class SeaPatchView : MonoBehaviour
    {
        public void SetShown(bool shown)
        {
            if (gameObject.activeSelf != shown)
            {
                gameObject.SetActive(shown);
            }
        }

        /// <summary>The disc's centre (scene), its up (the local vertical) and its radius, m.</summary>
        public void SetPose(Vector3 centre, Vector3 up, float radius)
        {
            transform.SetPositionAndRotation(centre, Quaternion.FromToRotation(Vector3.up, up));
            transform.localScale = new Vector3(radius, 1f, radius);
        }
    }
}

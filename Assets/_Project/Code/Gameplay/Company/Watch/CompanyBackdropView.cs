using UnityEngine;

namespace Spatium.Gameplay.Company.Watch
{
    /// <summary>
    /// The company scene's own picture — its camera (and listener) and the volume that sets its look — as one passive switch: off while
    /// the launch scene is up beside it, so that scene's camera, sky and exposure are the only ones on screen.
    /// </summary>
    public sealed class CompanyBackdropView : MonoBehaviour
    {
        [SerializeField] GameObject[] _objects;

        public void SetShown(bool shown)
        {
            for (int i = 0; i < _objects.Length; i++)
            {
                _objects[i].SetActive(shown);
            }
        }
    }
}

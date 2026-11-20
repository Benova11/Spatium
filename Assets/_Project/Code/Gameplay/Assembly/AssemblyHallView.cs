using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The integration hall in the scene (built by <c>AssemblySceneBuilder</c>). Passive (rules §6): the hall's cut-away
    /// groups are shown or hidden on command. Walls are indexed +X, −X, +Z, −Z (<see cref="WallCount"/>).
    /// </summary>
    public sealed class AssemblyHallView : MonoBehaviour
    {
        /// <summary>Walls in the order +X, −X, +Z, −Z.</summary>
        public const int WallCount = 4;

        [SerializeField] GameObject[] _walls = new GameObject[WallCount];
        [SerializeField] GameObject _roof;
        [SerializeField] GameObject _roofBay;
        [SerializeField] GameObject _openSky;

        /// <summary>Shows or hides one wall (with what is fixed to it).</summary>
        public void SetWallVisible(int wall, bool visible)
        {
            _walls[wall].SetActive(visible);
        }

        /// <summary>Shows or hides the roof structure outside the central bay.</summary>
        public void SetRoofVisible(bool visible)
        {
            _roof.SetActive(visible);
        }

        /// <summary>Shows or hides the roof's central bay over the stand (opened for vehicles taller than the hall).</summary>
        public void SetRoofBayVisible(bool visible)
        {
            _roofBay.SetActive(visible);
        }

        /// <summary>Shows or hides what the open roof lets in: the sky beyond it and the daylight on the stack above the hall.</summary>
        public void SetOpenSkyVisible(bool visible)
        {
            _openSky.SetActive(visible);
        }
    }
}

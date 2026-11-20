using Spatium.Gameplay.Session;
using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The hall's cut-away: a wall the camera has moved beyond is hidden, so a 55 m or 169 m stack can be framed from
    /// outside a 70 m hall; the roof hides when the camera rises above it; the roof's central bay opens when the vehicle
    /// rises above the clear height (UX spec §13: taller than the hall is allowed), and with the bay open the sky and its
    /// daylight show on what stands above the roof. Views change only when a state changes.
    /// </summary>
    public sealed class HallPresenter : IFramePresenter
    {
        /// <summary>A wall hides once the camera is this close to its plane (m), so the near clip never cuts it.</summary>
        const float WallMargin = 0.5f;

        readonly AssemblyHallView _view;
        readonly IAssemblyCameraPose _camera;
        readonly IDesignBounds _design;
        readonly AssemblyHallSettings _hall;
        readonly bool[] _wallVisible = new bool[AssemblyHallView.WallCount];
        bool _roofVisible, _roofBayVisible, _initialised;

        public HallPresenter(AssemblyHallView view, IAssemblyCameraPose camera, IDesignBounds design, AssemblyHallSettings hall)
        {
            _view = view;
            _camera = camera;
            _design = design;
            _hall = hall;
        }

        public void Present(float frameSeconds)
        {
            Vector3 eye = _camera.Position;
            float limit = _hall.HalfWidth - WallMargin;
            SetWall(0, eye.x < limit);
            SetWall(1, eye.x > -limit);
            SetWall(2, eye.z < limit);
            SetWall(3, eye.z > -limit);

            bool roof = eye.y < _hall.ClearHeight;
            bool bay = roof && _design.Vehicle.max.y < _hall.ClearHeight;
            if (!_initialised || roof != _roofVisible)
            {
                _roofVisible = roof;
                _view.SetRoofVisible(roof);
            }

            if (!_initialised || bay != _roofBayVisible)
            {
                _roofBayVisible = bay;
                _view.SetRoofBayVisible(bay);
                _view.SetOpenSkyVisible(!bay);
            }

            _initialised = true;
        }

        void SetWall(int wall, bool visible)
        {
            if (_initialised && _wallVisible[wall] == visible)
            {
                return;
            }

            _wallVisible[wall] = visible;
            _view.SetWallVisible(wall, visible);
        }
    }
}

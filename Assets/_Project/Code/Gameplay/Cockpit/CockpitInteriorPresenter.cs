using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Vehicles;

namespace Spatium.Gameplay.Cockpit
{
    /// <summary>The cockpit interior on screen, read-only (the instruments and displays drive it while it is shown).</summary>
    public interface ICockpitInterior
    {
        bool Shown { get; }

        /// <summary>The interior shown; null when none is.</summary>
        CockpitInteriorView View { get; }
    }

    /// <summary>
    /// Shows the interior while the camera is in the COCKPIT view (return UX §11.1, §11.6): attached to the seat's part at identity, the
    /// part's exterior shell hidden so the camera never looks at its back faces and the sun comes in through the interior's own window
    /// openings; otherwise hidden, the shell back. Runs after the camera, so the view switch and the interior agree in the same frame.
    /// </summary>
    public sealed class CockpitInteriorPresenter : IFramePresenter, ICockpitInterior
    {
        readonly ICockpitSeat _seat;
        readonly ICameraModeReader _camera;
        readonly ICockpitInteriorFactory _factory;
        PartView _hiddenShell;

        public CockpitInteriorPresenter(ICockpitSeat seat, ICameraModeReader camera, ICockpitInteriorFactory factory)
        {
            _seat = seat;
            _camera = camera;
            _factory = factory;
        }

        public bool Shown => View != null;

        public CockpitInteriorView View { get; private set; }

        public void Present(float frameSeconds)
        {
            if (_camera.Mode != CameraMode.Cockpit || !_seat.Available)
            {
                Hide();
                return;
            }

            CockpitInteriorView view = _factory.Get(_seat.PartId, _seat.Interior);
            if (view != View)
            {
                Hide();
                View = view;
            }

            view.AttachTo(_seat.Part.Visual);
            view.SetVisible(true);
            if (_hiddenShell != _seat.Part)
            {
                RestoreShell();
                _hiddenShell = _seat.Part;
                _hiddenShell.SetExteriorVisible(false);
            }
        }

        void Hide()
        {
            if (View != null)
            {
                View.SetVisible(false);
                View = null;
            }

            RestoreShell();
        }

        void RestoreShell()
        {
            if (_hiddenShell != null)
            {
                _hiddenShell.SetExteriorVisible(true);
                _hiddenShell = null;
            }
        }
    }
}
